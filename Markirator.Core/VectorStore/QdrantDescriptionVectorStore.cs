using Markirator.Core.Inference.LlmModels;
using Markirator.Core.Llm.Settings;
using Markirator.Core.VectorStore.Model;
using Microsoft.Extensions.Logging;
using Qdrant.Client;
using Qdrant.Client.Grpc;
using System.Security.Cryptography;
using System.Text;

namespace Markirator.Core.VectorStore;

internal sealed class QdrantDescriptionVectorStore : IDescriptionVectorStore
{
    private const string TextVectorName = "text-vector";
    private const string FaceVectorName = "face-vector";

    private const string PayloadFilePath = "image_path";
    private const string PayloadDescription = "description";
    private const string PayloadFileSize = "file_size";
    private const string PayloadCreationTime = "creation_time";
    private const string PayloadLastWriteTime = "last_write_time";
    private const string PayloadSchemaVersion = "schema_version";

    /// <summary>
    /// Page size when traversing the collection: points include face vectors,
    /// so keep pages small
    /// </summary>
    private const uint ScrollBatchSize = 64;

    private readonly ILlmSettings _settings;
    private readonly IEmbeddingGenerator _embeddingGenerator;
    private readonly ILogger<QdrantDescriptionVectorStore> _logger;
    private readonly IQdrantClientProvider _clientProvider;

    public QdrantDescriptionVectorStore(
        ILlmSettings settings,
        IEmbeddingGenerator embeddingGenerator,
        IQdrantClientProvider clientProvider,
        ILogger<QdrantDescriptionVectorStore> logger)
    {
        _settings = settings;
        _embeddingGenerator = embeddingGenerator;
        _clientProvider = clientProvider;
        _logger = logger;
    }

    /// <summary>
    /// The singleton provider owns the client (and its gRPC channel); this class only borrows it
    /// </summary>
    private QdrantClient Client => _clientProvider.GetClient();

    public async Task EnsureCollection(CancellationToken cancellationToken = default)
    {
        var collectionName = _settings.QdrantCollectionName;
        var collections = await Client.ListCollectionsAsync(cancellationToken);

        if (!collections.Any(x => x == collectionName))
        {
            await Client.CreateCollectionAsync(
                collectionName: collectionName,
                vectorsConfig: new VectorParamsMap
                {
                    Map =
                    {
                        {
                            TextVectorName,
                            new VectorParams
                            {
                                Size = _settings.QdrantTextVectorSize,
                                Distance = Distance.Cosine
                            }
                        },
                        {
                            // A file may contain multiple faces, so use a multivector
                            FaceVectorName,
                            new VectorParams
                            {
                                Size = _settings.QdrantFaceVectorSize,
                                Distance = Distance.Cosine,
                                MultivectorConfig = new MultiVectorConfig
                                {
                                    Comparator = MultiVectorComparator.MaxSim
                                }
                            }
                        }
                    }
                },
                hnswConfig: new HnswConfigDiff
                {
                    M = 64,
                    EfConstruct = 100,
                    OnDisk = true
                },
                cancellationToken: cancellationToken);

            _logger.LogInformation("Qdrant collection {Collection} created", collectionName);
        }

        await EnsurePayloadIndex(collectionName, PayloadFilePath, PayloadSchemaType.Keyword, cancellationToken);
        await EnsurePayloadIndex(collectionName, PayloadSchemaVersion, PayloadSchemaType.Integer, cancellationToken);
    }

    private async Task EnsurePayloadIndex(
        string collectionName,
        string fieldName,
        PayloadSchemaType schemaType,
        CancellationToken cancellationToken)
    {
        try
        {
            await Client.CreatePayloadIndexAsync(
                collectionName: collectionName,
                fieldName: fieldName,
                schemaType: schemaType,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            // The index already exists: this is not an error
            _logger.LogDebug(ex, "Payload index for {Field} already exists", fieldName);
        }
    }

    public async Task Upsert(DescriptionRecord record, CancellationToken cancellationToken = default)
    {
        var textVector = await _embeddingGenerator.Generate(
            record.Description,
            EmbeddingPurpose.Document,
            cancellationToken);

        var vectors = new Dictionary<string, Vector>
        {
            [TextVectorName] = textVector
        };

        if (record.Faces.Count > 0)
        {
            var multiVector = new Vector { MultiDense = new MultiDenseVector() };

            foreach (var face in record.Faces)
            {
                var dense = new DenseVector();
                dense.Data.AddRange(face);
                multiVector.MultiDense.Vectors.Add(dense);
            }

            vectors[FaceVectorName] = multiVector;
        }

        var point = new PointStruct
        {
            Id = new PointId { Uuid = BuildPointId(record.FilePath).ToString() },
            Vectors = vectors,
            Payload =
            {
                [PayloadFilePath] = record.FilePath,
                [PayloadDescription] = record.Description,
                [PayloadFileSize] = record.Size,
                [PayloadCreationTime] = record.CreationTimeUtc.ToString("o"),
                [PayloadLastWriteTime] = record.LastWriteTimeUtc.ToString("o"),
                [PayloadSchemaVersion] = _settings.EmbeddSchemaVersion
            }
        };

        await Client.UpsertAsync(
            _settings.QdrantCollectionName,
            [point],
            cancellationToken: cancellationToken);
    }

    public async Task<DescriptionRecord?> GetByFilePath(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(filePath))
            return null;

        var pointId = new PointId { Uuid = BuildPointId(filePath).ToString() };

        var points = await Client.RetrieveAsync(
            collectionName: _settings.QdrantCollectionName,
            ids: [pointId],
            withPayload: true,
            withVectors: true,
            cancellationToken: cancellationToken);

        var point = points.FirstOrDefault();

        return point == null ? null : ToRecord(point.Payload, ExtractFaceVectors(point));
    }

    public Task Delete(IEnumerable<string> filePaths, CancellationToken cancellationToken = default)
    {
        var ids = filePaths
            .Select(path => new PointId { Uuid = BuildPointId(path).ToString() })
            .ToList();

        if (ids.Count == 0)
            return Task.CompletedTask;

        return Client.DeleteAsync(
            _settings.QdrantCollectionName,
            ids,
            cancellationToken: cancellationToken);
    }

    public async Task<DescriptionRecord[]> SearchByText(
        string query,
        float? scoreThreshold,
        IReadOnlyList<string>? filePaths,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query) || filePaths is { Count: 0 })
            return [];

        var queryVector = await _embeddingGenerator.Generate(
            query,
            EmbeddingPurpose.Query,
            cancellationToken);

        var hits = await Client.SearchAsync(
            collectionName: _settings.QdrantCollectionName,
            vector: queryVector,
            vectorName: TextVectorName,
            filter: BuildSearchFilter(filePaths),
            scoreThreshold: scoreThreshold,
            limit: _settings.QdrantSearchLimit,
            cancellationToken: cancellationToken);

        if (hits.Count == 0)
            return [];

        var scores = hits
            .GroupBy(x => x.Id.Uuid)
            .ToDictionary(g => g.Key, g => g.Max(x => x.Score));

        return await Materialize(hits.Select(x => x.Id), scores, cancellationToken);
    }

    public async Task<DescriptionRecord[]> SearchByFaces(
        IReadOnlyList<float[]> faceEmbeddings,
        float? scoreThreshold,
        IReadOnlyList<string>? filePaths,
        CancellationToken cancellationToken = default)
    {
        if (faceEmbeddings.Count == 0 || filePaths is { Count: 0 })
            return [];

        var scores = new Dictionary<string, float>();
        var pointIds = new List<PointId>();
        var limit = _settings.QdrantSearchLimit;
        var filter = BuildSearchFilter(filePaths);

        foreach (var faceEmbedding in faceEmbeddings)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var hits = await Client.SearchAsync(
                collectionName: _settings.QdrantCollectionName,
                vector: faceEmbedding,
                vectorName: FaceVectorName,
                filter: filter,
                scoreThreshold: scoreThreshold,
                limit: limit,
                cancellationToken: cancellationToken);

            foreach (var hit in hits)
            {
                var id = hit.Id.Uuid;

                // The same photo may match multiple faces: take the best score
                if (!scores.TryGetValue(id, out var existing) || hit.Score > existing)
                    scores[id] = hit.Score;

                pointIds.Add(hit.Id);
            }
        }

        return pointIds.Count == 0
            ? []
            : await Materialize(pointIds, scores, cancellationToken);
    }

    public async Task<long> CountOutdated(CancellationToken cancellationToken = default)
    {
        var count = await Client.CountAsync(
            collectionName: _settings.QdrantCollectionName,
            filter: OutdatedFilter(),
            exact: true,
            cancellationToken: cancellationToken);

        return (long)count;
    }

    internal static Filter? BuildSearchFilter(IReadOnlyList<string>? filePaths)
    {
        if (filePaths == null)
            return null;

        // Use the existing keyword payload: older points need no migration/reindex.
        // SearchAsync applies this before top-K, rather than filtering a global result page.
        return new Filter { Must = { Conditions.Match(PayloadFilePath, filePaths) } };
    }

    public async Task<ReindexDescriptionsResult> ReindexOutdated(
        IProgress<float>? progress,
        CancellationToken cancellationToken = default)
    {
        var collectionName = _settings.QdrantCollectionName;

        var total = (long)await Client.CountAsync(
            collectionName: collectionName,
            exact: true,
            cancellationToken: cancellationToken);

        var processed = 0;
        var reindexed = 0;
        var upToDate = 0;
        var failed = 0;

        PointId? offset = null;

        // Page through the entire collection rather than filtering for outdated points: Upsert changes
        // schema_version under that filter, so the filtered traversal would never converge
        do
        {
            cancellationToken.ThrowIfCancellationRequested();

            var response = await Client.ScrollAsync(
                collectionName: collectionName,
                limit: ScrollBatchSize,
                offset: offset,
                payloadSelector: true,
                vectorsSelector: true,
                cancellationToken: cancellationToken);

            foreach (var point in response.Result)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    if (GetSchemaVersion(point.Payload) == _settings.EmbeddSchemaVersion)
                    {
                        upToDate++;
                        continue;
                    }

                    var record = ToRecord(point.Payload, ExtractFaceVectors(point));

                    if (string.IsNullOrWhiteSpace(record.Description))
                    {
                        // Nothing to recalculate, but mark the point or it will remain "outdated" forever
                        await StampSchemaVersion(point.Id, cancellationToken);
                        upToDate++;
                        continue;
                    }

                    await Upsert(record, cancellationToken);
                    reindexed++;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // A single point failure must not abort the entire reindexing operation
                    failed++;
                    _logger.LogError(ex, "Failed to reindex point {PointId}", point.Id);
                }
                finally
                {
                    processed++;
                    progress?.Report((float)processed / Math.Max(1, total) * 100);
                }
            }

            offset = response.NextPageOffset;
        }
        while (offset is not null);

        _logger.LogInformation(
            "Reindex finished: {Reindexed} reindexed, {UpToDate} up to date, {Failed} failed",
            reindexed,
            upToDate,
            failed);

        return new ReindexDescriptionsResult(total, reindexed, upToDate, failed);
    }

    /// <summary>
    /// Points calculated using another schema version or with no version marker
    /// </summary>
    private Filter OutdatedFilter() => new()
    {
        MustNot = { Conditions.Match(PayloadSchemaVersion, _settings.EmbeddSchemaVersion) }
    };

    /// <summary>
    /// Marks a point with the current schema version without changing its vectors.
    /// Used when there is nothing to recalculate, but the point would otherwise remain "outdated" forever.
    /// </summary>
    private Task StampSchemaVersion(PointId pointId, CancellationToken cancellationToken)
    {
        // All application points use UUIDs (see BuildPointId); skip points from other sources
        if (!Guid.TryParse(pointId.Uuid, out var guid))
        {
            _logger.LogWarning("Point {PointId} has an unexpected id format, skipped", pointId);
            return Task.CompletedTask;
        }

        return Client.SetPayloadAsync(
            collectionName: _settings.QdrantCollectionName,
            payload: new Dictionary<string, Value>
            {
                [PayloadSchemaVersion] = _settings.EmbeddSchemaVersion
            },
            id: guid,
            cancellationToken: cancellationToken);
    }

    private static int GetSchemaVersion(IReadOnlyDictionary<string, Value> payload) =>
        payload.TryGetValue(PayloadSchemaVersion, out var value) ? (int)value.IntegerValue : 0;

    /// <summary>
    /// Loads payloads and vectors for the matched IDs
    /// </summary>
    private async Task<DescriptionRecord[]> Materialize(
        IEnumerable<PointId> pointIds,
        IReadOnlyDictionary<string, float> scores,
        CancellationToken cancellationToken)
    {
        var uniqueIds = pointIds.DistinctBy(x => x.Uuid).ToList();

        var points = await Client.RetrieveAsync(
            collectionName: _settings.QdrantCollectionName,
            ids: uniqueIds,
            withPayload: true,
            withVectors: true,
            cancellationToken: cancellationToken);

        return [.. points
            .Select(point => ToRecord(
                point.Payload,
                ExtractFaceVectors(point),
                scores.TryGetValue(point.Id.Uuid, out var score) ? score : 0))
            .OrderByDescending(x => x.Score)];
    }

    private static DescriptionRecord ToRecord(
        IReadOnlyDictionary<string, Value> payload,
        IReadOnlyList<float[]> faces,
        float score = 0)
    {
        return new DescriptionRecord(
            FilePath: GetString(payload, PayloadFilePath),
            Description: GetString(payload, PayloadDescription),
            Size: payload.TryGetValue(PayloadFileSize, out var size) ? size.IntegerValue : 0,
            CreationTimeUtc: GetDateTime(payload, PayloadCreationTime),
            LastWriteTimeUtc: GetDateTime(payload, PayloadLastWriteTime),
            Faces: faces,
            Score: score);
    }

    private static string GetString(IReadOnlyDictionary<string, Value> payload, string key) =>
        payload.TryGetValue(key, out var value) ? value.StringValue : string.Empty;

    private static DateTime GetDateTime(IReadOnlyDictionary<string, Value> payload, string key) =>
        DateTime.TryParse(GetString(payload, key), out var value) ? value : default;

    /// <summary>
    /// Extracts face embeddings from a point's multivector
    /// </summary>
    private static List<float[]> ExtractFaceVectors(RetrievedPoint point)
    {
        var faces = new List<float[]>();

        if (point.Vectors?.Vectors?.Vectors == null)
            return faces;

        if (!point.Vectors.Vectors.Vectors.TryGetValue(FaceVectorName, out var faceVector))
            return faces;

        var multiVector = faceVector.GetMultiVector();
        if (multiVector == null)
            return faces;

        foreach (var dense in multiVector.Vectors)
            faces.Add([.. dense.Data]);

        return faces;
    }

    /// <summary>
    /// Stable point identifier derived from the full file path
    /// </summary>
    private static Guid BuildPointId(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        var hash = SHA1.HashData(Encoding.UTF8.GetBytes(filePath));

        var guidBytes = new byte[16];
        Array.Copy(hash, 0, guidBytes, 0, 16);
        guidBytes[6] = (byte)((guidBytes[6] & 0x0F) | 0x50);
        guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80);

        return new Guid(guidBytes);
    }
}

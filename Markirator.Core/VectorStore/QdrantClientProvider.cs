using Markirator.Core.Llm.Settings;
using Qdrant.Client;

namespace Markirator.Core.VectorStore;

/// <summary>
/// Owns the single Qdrant client. <see cref="QdrantClient"/> is thread-safe and
/// maintains a gRPC channel: recreating the channel for every use case call costs more
/// than the request itself. The channel is recreated only when the configured address or key changes.
/// </summary>
internal interface IQdrantClientProvider : IDisposable
{
    QdrantClient GetClient();
}

internal sealed class QdrantClientProvider(ILlmSettings settings) : IQdrantClientProvider
{
    private readonly Lock _lock = new();

    private QdrantClient? _client;
    private (Uri Uri, string ApiKey)? _key;
    private bool _isDisposed;

    public QdrantClient GetClient()
    {
        var key = (settings.QdrantUri, settings.QdrantApiKey);

        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);

            if (_client is not null && _key == key)
                return _client;

            // The address changed at runtime: the old channel is no longer needed
            _client?.Dispose();

            _client = new QdrantClient(
                address: key.Item1,
                apiKey: string.IsNullOrWhiteSpace(key.Item2) ? null : key.Item2);
            _key = key;

            return _client;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed)
                return;

            _client?.Dispose();
            _client = null;
            _isDisposed = true;
        }
    }
}

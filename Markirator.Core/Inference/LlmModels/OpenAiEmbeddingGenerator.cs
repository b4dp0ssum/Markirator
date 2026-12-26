using Markirator.Core.Llm.Settings;
using OpenAI;
using System.ClientModel;
using System.ClientModel.Primitives;

namespace Markirator.Core.Inference.LlmModels;

internal class OpenAiEmbeddingGenerator(ILlmSettings settings) : IEmbeddingGenerator
{
    private readonly Lock _clientLock = new();

    private OpenAIClient? _client;
    private ClientKey? _clientKey;

    /// <summary>
    /// All settings that determine client setup: while these remain unchanged, there is no need
    /// to recreate the client (and its connection pool) for every embedding
    /// </summary>
    private readonly record struct ClientKey(string Uri, string ApiKey, double TimeoutSec, int MaxRetries);

    public async Task<float[]> Generate(
        string text,
        EmbeddingPurpose purpose,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(settings.EmbeddModelName))
            throw new InvalidOperationException("Embedding model name is not configured");

        var client = BuildClient();

        try
        {
            var response = await client
                .GetEmbeddingClient(settings.EmbeddModelName)
                .GenerateEmbeddingAsync(PrepareText(text, purpose), cancellationToken: cancellationToken);

            return EmbeddingText.Normalize(response.Value.ToFloats().ToArray());
        }
        catch (Exception ex) when (ex is OperationCanceledException or TimeoutException
                                   && !cancellationToken.IsCancellationRequested)
        {
            // A timeout must not be treated as user cancellation and abort the entire batch
            throw new TimeoutException(
                $"Embedding model did not answer within {settings.EmbeddModelTimeOutSec:F0}s. "
              + "Increase Llm.EmbeddModelTimeOutSec.",
                ex);
        }
    }

    private string PrepareText(string text, EmbeddingPurpose purpose) =>
        EmbeddingText.ApplyPrefix(
            text,
            purpose,
            settings.EmbeddDocumentPrefix,
            settings.EmbeddQueryPrefix);

    private OpenAIClient BuildClient()
    {
        var key = new ClientKey(
            settings.EmbeddModelUri,
            settings.EmbeddModelApiKey,
            settings.EmbeddModelTimeOutSec,
            settings.MaxRetries);

        lock (_clientLock)
        {
            if (_client is not null && _clientKey == key)
                return _client;

            var credential = new ApiKeyCredential(
                string.IsNullOrWhiteSpace(key.ApiKey) ? "not-needed" : key.ApiKey);

            var options = new OpenAIClientOptions
            {
                Endpoint = new Uri(key.Uri),
                NetworkTimeout = TimeSpan.FromSeconds(Math.Max(1, key.TimeoutSec)),
                RetryPolicy = new ClientRetryPolicy(key.MaxRetries)
            };

            _client = new OpenAIClient(credential, options);
            _clientKey = key;

            return _client;
        }
    }
}

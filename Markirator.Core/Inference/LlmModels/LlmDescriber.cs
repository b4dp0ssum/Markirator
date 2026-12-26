using Markirator.Core.Llm.Settings;
using Microsoft.Extensions.Logging;
using OpenAI;
using OpenAI.Chat;
using System.ClientModel;
using System.ClientModel.Primitives;
using System.Diagnostics;

namespace Markirator.Core.Inference.LlmModels;

internal class LlmDescriber(ILlmSettings settings, ILogger<LlmDescriber> logger) : ILlmDescriber
{
    private readonly Lock _clientLock = new();

    private OpenAIClient? _client;
    private ClientKey? _clientKey;

    /// <summary>
    /// All settings that determine client setup: while these remain unchanged, there is no need
    /// to recreate the client (and its connection pool) for every file in the batch
    /// </summary>
    private readonly record struct ClientKey(string Uri, string ApiKey, TimeSpan Timeout, int MaxRetries);

    public async Task<string> DescribeImage(byte[] imageJpeg, CancellationToken cancellationToken = default)
    {
        var parts = new List<ChatMessageContentPart>
        {
            ChatMessageContentPart.CreateImagePart(BinaryData.FromBytes(imageJpeg), "image/jpeg"),
            ChatMessageContentPart.CreateTextPart(settings.ImagePrompt)
        };

        return await Complete(parts, settings.DescriptionModelTimeOutSec, cancellationToken);
    }

    public async Task<string> DescribeVideo(
        IReadOnlyList<byte[]> framesJpeg,
        CancellationToken cancellationToken = default)
    {
        if (framesJpeg.Count == 0)
            throw new ArgumentException("No frames to describe", nameof(framesJpeg));

        var parts = new List<ChatMessageContentPart>
        {
            ChatMessageContentPart.CreateTextPart(settings.VideoPrompt)
        };

        foreach (var frame in framesJpeg)
            parts.Add(ChatMessageContentPart.CreateImagePart(BinaryData.FromBytes(frame), "image/jpeg"));

        // Processing a batch of frames takes proportionally longer than a single image,
        // so increase the timeout accordingly
        var timeoutSec = settings.DescriptionModelTimeOutSec * framesJpeg.Count;

        return await Complete(parts, timeoutSec, cancellationToken);
    }

    private async Task<string> Complete(
        List<ChatMessageContentPart> parts,
        double timeoutSec,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(settings.DescriptionModelName))
            throw new InvalidOperationException("Description model name is not configured");

        var timeout = TimeSpan.FromSeconds(Math.Max(1, timeoutSec));
        var client = BuildClient(timeout);
        var messages = new[] { new UserChatMessage(parts) };

        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await client
                .GetChatClient(settings.DescriptionModelName)
                .CompleteChatAsync(messages, cancellationToken: cancellationToken);

            var content = response.Value.Content;

            logger.LogDebug(
                "Description model answered in {ElapsedMs}ms (timeout {TimeoutSec}s)",
                stopwatch.ElapsedMilliseconds,
                timeout.TotalSeconds);

            return content.Count > 0 ? content[0].Text : string.Empty;
        }
        catch (Exception ex) when (ex is OperationCanceledException or TimeoutException
                                   && !cancellationToken.IsCancellationRequested)
        {
            // The complete response arrives only after inference, so a short timeout breaks
            // the connection after the model has already started processing.
            // Change the exception type: higher up the stack, OperationCanceledException
            // is treated as user cancellation and aborts the entire batch.
            throw new TimeoutException(
                $"Description model did not answer within {timeout.TotalSeconds:F0}s "
              + $"(waited {stopwatch.Elapsed.TotalSeconds:F0}s). "
              + "Increase Llm.DescriptionModelTimeOutSec.",
                ex);
        }
    }

    private OpenAIClient BuildClient(TimeSpan timeout)
    {
        var key = new ClientKey(
            settings.DescriptionModelUri,
            settings.DescriptionModelApiKey,
            timeout,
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
                NetworkTimeout = key.Timeout,

                // NetworkTimeout applies to each attempt separately; otherwise, the client
                // aborts long inference and forces the server to repeat it
                RetryPolicy = new ClientRetryPolicy(key.MaxRetries)
            };

            _client = new OpenAIClient(credential, options);
            _clientKey = key;

            return _client;
        }
    }
}

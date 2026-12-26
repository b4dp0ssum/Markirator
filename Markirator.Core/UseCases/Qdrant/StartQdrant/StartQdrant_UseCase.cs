using Markirator.Core.UseCases.Common;
using Markirator.Core.VectorStore;
using Markirator.Core.VectorStore.Model;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Qdrant.StartQdrant;

/// <summary>
/// Starts the local Qdrant server and waits until it listens on the configured port.
/// Leaves an already running server unchanged, including one started externally in Docker or manually
/// </summary>
internal class StartQdrant_UseCase(
    IQdrantServer server,
    ILogger<StartQdrant_UseCase> logger)
    : BaseUseCase<EmptyParams, QdrantStartResult>(logger), IStartQdrant_UseCase
{
    protected override Task<QdrantStartResult> ExecuteCore(EmptyParams @params, CancellationToken cancellationToken)
    {
        return server.Start(cancellationToken);
    }
}

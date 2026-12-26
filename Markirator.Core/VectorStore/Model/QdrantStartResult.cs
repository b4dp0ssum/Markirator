namespace Markirator.Core.VectorStore.Model;

public enum QdrantStartOutcome
{
    /// <summary>The server was already listening at the configured address; nothing was started</summary>
    AlreadyRunning,

    /// <summary>The process started and its port became available</summary>
    Started,

    /// <summary>Could not find <c>qdrant.exe</c>; the server is not installed</summary>
    ExecutableNotFound,

    /// <summary>The process failed to start, crashed, or did not open its port within the timeout</summary>
    Failed
}

/// <param name="Outcome">Outcome of the startup attempt</param>
/// <param name="ExecutablePath">File that was to be launched</param>
/// <param name="Error">Failure reason to display to the user</param>
public record QdrantStartResult(QdrantStartOutcome Outcome, string? ExecutablePath, string? Error);

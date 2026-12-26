namespace Markirator.Core.VectorStore.Model;

/// <summary>
/// Local Qdrant server status: whether it is listening at the configured address
/// and whether an executable is available to start it.
/// </summary>
/// <param name="IsRunning">The configured address accepts a TCP connection</param>
/// <param name="Address">Address checked (gRPC host:port)</param>
/// <param name="ExecutablePath">Located <c>qdrant.exe</c>; <c>null</c> if the server is not installed</param>
public record QdrantServerStatus(bool IsRunning, string Address, string? ExecutablePath)
{
    /// <summary>The executable is available and can be started</summary>
    public bool IsInstalled => !string.IsNullOrWhiteSpace(ExecutablePath);
}

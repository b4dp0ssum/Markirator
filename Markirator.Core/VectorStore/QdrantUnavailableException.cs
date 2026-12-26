namespace Markirator.Core.VectorStore;

public sealed class QdrantUnavailableException(Exception innerException)
    : Exception(
        "Cannot connect to Qdrant. Description search requires a running Qdrant server.\n\n" +
        "For a local server, open LLM Describe and click START QDRANT. " +
        "For a remote server, make sure it is running and reachable. " +
        "Check the Qdrant connection settings, then try again.",
        innerException);

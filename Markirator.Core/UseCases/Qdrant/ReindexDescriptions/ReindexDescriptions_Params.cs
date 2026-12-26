namespace Markirator.Core.UseCases.Qdrant.ReindexDescriptions;

/// <param name="Progress">Progress as a percentage</param>
public record ReindexDescriptions_Params(IProgress<float>? Progress);

namespace Markirator.Core.UseCases.Tools.MediaDescription;

/// <summary>
/// Result of processing a single media file with the vision model
/// </summary>
/// <param name="Description">Text description of the file</param>
/// <param name="Faces">Embeddings of faces detected in the file</param>
internal record MediaDescription(string Description, IReadOnlyList<float[]> Faces);

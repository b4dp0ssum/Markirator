using Markirator.Core.UseCases.Tools.Targets;

namespace Markirator.Core.UseCases.Complex.GenerateTagsWD;

/// <param name="Targets">Galleries / directories / files to process</param>
/// <param name="Rewrite">
/// Regenerate tags for files that already have at least one WD_Tag attribute.
/// Existing WD_Tag attributes are removed and replaced with new ones; if false, the file is skipped.
/// </param>
/// <param name="Threshold">Model confidence threshold</param>
/// <param name="TopK">Maximum number of tags per file</param>
/// <param name="Progress">Progress as a percentage</param>
public record GenerateTagsWD_Params(
    Targets Targets,
    bool Rewrite,
    float Threshold = 0.35f,
    int TopK = 20,
    IProgress<float>? Progress = null);

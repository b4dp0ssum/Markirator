using Markirator.Core.UseCases.Tools.Targets;

namespace Markirator.Core.UseCases.Complex.GenerateDescriptionsLlm;

/// <param name="Targets">Galleries / directories / files to process</param>
/// <param name="Rewrite">Overwrite existing descriptions</param>
/// <param name="Progress">Progress as a percentage</param>
public record GenerateDescriptionsLlm_Params(
    Targets Targets,
    bool Rewrite,
    IProgress<float>? Progress);

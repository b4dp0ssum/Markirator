using Markirator.Core.UseCases.Tools.Targets;

namespace Markirator.Core.UseCases.Complex.GenerateTagsYolo;

public record GenerateTagsYolo_Params(
    Targets Targets,
    float Confidence,
    int TopK,
    IProgress<float>? Progress);

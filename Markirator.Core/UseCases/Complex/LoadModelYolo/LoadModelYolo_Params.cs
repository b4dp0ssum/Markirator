using Markirator.Core.Inference.YoloModels;

namespace Markirator.Core.UseCases.Complex.LoadModelYolo;

public record LoadModelYolo_Params(string ModelPath, YoloTagMode Mode);

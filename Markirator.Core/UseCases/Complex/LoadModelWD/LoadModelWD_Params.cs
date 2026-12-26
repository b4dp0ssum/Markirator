namespace Markirator.Core.UseCases.Complex.LoadModelWD;

/// <param name="ModelPath">Path to the .onnx model file</param>
/// <param name="TagsPath">Path to the tags file (csv or txt)</param>
public record LoadModelWD_Params(string ModelPath, string TagsPath);

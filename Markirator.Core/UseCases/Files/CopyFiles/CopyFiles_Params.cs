namespace Markirator.Core.UseCases.Files.CopyFiles;

public sealed record CopyFiles_Params(
    IReadOnlyList<string> FilePaths,
    string DestinationDirectory,
    IProgress<float>? Progress = null);

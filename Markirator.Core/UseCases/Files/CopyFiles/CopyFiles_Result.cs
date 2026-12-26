namespace Markirator.Core.UseCases.Files.CopyFiles;

public sealed record CopyFiles_Result(int CopiedCount, string[] Errors);

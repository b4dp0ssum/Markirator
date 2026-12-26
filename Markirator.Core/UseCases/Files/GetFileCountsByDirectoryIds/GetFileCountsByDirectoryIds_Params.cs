namespace Markirator.Core.UseCases.Files.GetFileCountsByDirectoryIds;

public record GetFileCountsByDirectoryIds_Params(IEnumerable<Guid> DirectoryIds);

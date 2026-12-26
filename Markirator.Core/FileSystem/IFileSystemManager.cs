namespace Markirator.Core.FileSystem;

internal interface IFileSystemManager
{
    IReadOnlySet<string> Find(string rootDir, string pattern = "*", string? regex = null);
    string GetCurrentDirectory();
    IReadOnlySet<string> GetNotExisted(IEnumerable<string> pathList);
}
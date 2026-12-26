using System.Text.RegularExpressions;

namespace Markirator.Core.FileSystem;

internal class FileSystemManager : IFileSystemManager
{
    public string GetCurrentDirectory() => Directory.GetCurrentDirectory();

    public IReadOnlySet<string> Find(string rootDir, string pattern = "*", string? regex = null)
    {
        var files = Directory.GetFiles(rootDir, pattern, SearchOption.AllDirectories);

        if (!string.IsNullOrEmpty(regex))
        {
            var reg = new Regex(regex);
            files = [.. files.Where(path => reg.IsMatch(Path.GetFileName(path)))];
        }

        // Windows paths are case-insensitive: return a set with an ordinal-ignore-case comparer,
        // or the caller's Contains check would miss d:\photos vs D:\Photos
        return files.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlySet<string> GetNotExisted(IEnumerable<string> pathList)
    {
        var notExisted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in pathList)
        {
            if (!Directory.Exists(path))
                notExisted.Add(path);
        }

        return notExisted;
    }
}

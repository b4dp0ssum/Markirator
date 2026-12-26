namespace Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;

internal static class PathExtensions
{
    public static char DeepbooruPathSeparator = '\\';

    public static char XnViewPathSeparator = '/';

    public const string EvaluatedTagsFolderName = "EvaluatedTags";

    public static string PrepareDeepbooruPath(string filePath)
    {
        return filePath.Replace(DeepbooruPathSeparator, XnViewPathSeparator);
    }

    public static string BuildImagePath(string imagesCatalogPath, string folder, string fileName)
    {
        if (folder.FirstOrDefault() == '@')
        {
            folder = folder.TrimStart('@');
            folder = Path.Combine(imagesCatalogPath, folder);
        }

        return Path.Combine(folder, fileName);
    }

    public static string GetImagePath(this ImageTagsInfo fileInfo)
    {
        return Path.GetFileName(fileInfo.FilePath);
    }

    public static string? GetXnViewFolderPath(string filePath, string imagesCatalogPath)
    {
        string? folder = Path.GetDirectoryName(filePath);

        // The image directory is entered manually in settings, while the file path comes from the index:
        // on Windows, d:\photos and D:\Photos are the same folder, so compare case-insensitively
        if (folder?.StartsWith(imagesCatalogPath, StringComparison.OrdinalIgnoreCase) == true)
        {
            folder = folder[imagesCatalogPath.Length..];
            folder = folder.Replace(DeepbooruPathSeparator, XnViewPathSeparator);
            folder = folder.TrimStart(XnViewPathSeparator);

            if (!folder.EndsWith(XnViewPathSeparator))
                folder += XnViewPathSeparator;

            return $"@{folder}";
        }

        return null;
    }

    public static string GetEvaluatedTagsFolderPath()
        => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, EvaluatedTagsFolderName);
}

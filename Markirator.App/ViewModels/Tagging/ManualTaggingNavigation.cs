using Markirator.App.ViewModels.Files;
using System;
using System.Collections.Generic;
using System.IO;

namespace Markirator.App.ViewModels.Tagging;

public static class ManualTaggingNavigation
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tif", ".tiff", ".avif"
    };

    public static bool IsImage(FileInfoViewModel file) => ImageExtensions.Contains(Path.GetExtension(file.FilePath));

    public static FileInfoViewModel? FindNext(IReadOnlyList<FileInfoViewModel> files, FileInfoViewModel current)
    {
        var found = false;
        var directory = Path.GetDirectoryName(current.FilePath);
        foreach (var file in files)
        {
            if (found && file.IsIndexed && IsImage(file)
                && string.Equals(Path.GetDirectoryName(file.FilePath), directory, StringComparison.OrdinalIgnoreCase))
                return file;
            if (file == current)
                found = true;
        }
        // Stay on the last image without moving to another folder or wrapping to the start of the list.
        return null;
    }
}

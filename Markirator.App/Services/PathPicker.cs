using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Markirator.App.Services;

/// <summary>
/// Native pickers owned by the current main window; no window is retained.
/// </summary>
public sealed class PathPicker : IPathPicker
{
    private readonly Func<IStorageProvider?> _storageProvider;

    public PathPicker() : this(() => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow?.StorageProvider)
    {
    }

    internal PathPicker(Func<IStorageProvider?> storageProvider) => _storageProvider = storageProvider;

    public async Task<string?> PickFileAsync(
        string title, string typeName, string[] patterns, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_storageProvider() is not { } provider)
            return null;

        var files = await provider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(typeName) { Patterns = patterns }]
        });

        return GetLocalPath(files, cancellationToken);
    }

    public async Task<string?> PickFolderAsync(string title, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_storageProvider() is not { } provider)
            return null;

        var folders = await provider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false
        });

        return GetLocalPath(folders, cancellationToken);
    }

    private static string? GetLocalPath<T>(IReadOnlyList<T> items, CancellationToken cancellationToken)
        where T : IStorageItem
    {
        try
        {
            // Avalonia's native picker has no cancellation token. Observe cancellation
            // after it returns, without abandoning the native dialog or its handles.
            cancellationToken.ThrowIfCancellationRequested();
            return items.Count > 0 ? items[0].TryGetLocalPath() : null;
        }
        finally
        {
            foreach (var item in items)
                item.Dispose();
        }
    }
}

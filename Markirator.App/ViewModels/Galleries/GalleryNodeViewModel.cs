using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.ObjectModel;

namespace Markirator.App.ViewModels.Galleries;

public partial class GalleryNodeViewModel : ObservableObject
{
    [ObservableProperty] private Guid _id;

    // Database directory ID: equals Id for a directory node, but a gallery root's Id
    // identifies the gallery itself and cannot be used to look up file counts
    [ObservableProperty] private Guid _directoryId;

    [ObservableProperty] private string _name;
    [ObservableProperty] private string _path;
    [ObservableProperty] private bool _isGallery;
    [ObservableProperty] private string? _regex;

    [ObservableProperty] private int _fileCount;
    [ObservableProperty] private int _taggedFileCount;

    // Aggregated totals (own + all descendants) — used for the file count and tag coverage indicator
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AllTagged))]
    [NotifyPropertyChangedFor(nameof(PartiallyTagged))]
    private int _totalFileCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AllTagged))]
    [NotifyPropertyChangedFor(nameof(PartiallyTagged))]
    private int _totalTaggedFileCount;

    [ObservableProperty] private ObservableCollection<GalleryNodeViewModel> _children;

    public bool HasChildren => Children != null && Children.Count > 0;

    public bool AllTagged => TotalFileCount > 0 && TotalTaggedFileCount >= TotalFileCount;
    public bool PartiallyTagged => TotalTaggedFileCount > 0 && TotalTaggedFileCount < TotalFileCount;

    // CTOR
    public GalleryNodeViewModel(string name, string path, bool isGallery, Guid id = default, string? regex = null)
    {
        _id = id;
        _directoryId = isGallery ? Guid.Empty : id;
        _name = name;
        _path = path;
        _isGallery = isGallery;
        _regex = regex;
        _children = [];
    }

    public void AddChild(GalleryNodeViewModel child)
    {
        Children.Add(child);
    }
}

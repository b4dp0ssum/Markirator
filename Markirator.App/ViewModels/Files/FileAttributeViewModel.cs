using CommunityToolkit.Mvvm.ComponentModel;
using Markirator.Core.GalleryManagement.Model;
using System;

namespace Markirator.App.ViewModels.Files;

public partial class FileAttributeViewModel : ObservableObject
{
    private readonly FileAttribute _source;

    [ObservableProperty]
    private string? _name;

    [ObservableProperty]
    private string? _value;

    public Guid Id => _source.Id;

    public Guid FileInfoId => _source.FileInfoId;

    public DateTime Timestamp => _source.Timestamp;

    public FileAttributeViewModel(FileAttribute source)
    {
        _source = source;

        this.Name = source.Name;
        this.Value = source.Value;
    }
}

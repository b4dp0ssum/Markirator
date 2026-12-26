using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;

namespace Markirator.App.ViewModels.Files;

public partial class AttributeEditorDialogViewModel : ViewModelBase
{
    private readonly ICloseable _closeable;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _value = string.Empty;

    public Guid FileId { get; }

    public Guid? AttributeId { get; }

    private bool IsEditing => this.AttributeId is not null;

    public bool IsConfirmed { get; private set; }

    // CTOR
    public AttributeEditorDialogViewModel(
        ICloseable closeable,
        Guid fileId,
        Guid? attributeId = null,
        string? name = null,
        string? value = null)
    {
        _closeable = closeable;

        this.FileId = fileId;
        this.AttributeId = attributeId;
        this.Name = name ?? string.Empty;
        this.Value = value ?? string.Empty;
    }

    [RelayCommand]
    private void Ok()
    {
        IsConfirmed = true;
        _closeable.Close();
    }

    [RelayCommand]
    private void Cancel()
    {
        IsConfirmed = false;
        _closeable.Close();
    }
}

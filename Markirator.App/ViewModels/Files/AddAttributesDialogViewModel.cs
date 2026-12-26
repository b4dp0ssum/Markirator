using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.ViewModels.Dialogs;
using Markirator.Core.UseCases.FileAttributes.AddFileAttributes;
using System;
using System.Collections.ObjectModel;
using System.Linq;

namespace Markirator.App.ViewModels.Files;

public partial class AddAttributesDialogViewModel(int fileCount) : ViewModelBase, IDialogCloseSource
{
    public string TitleSuffix { get; } = $"to {fileCount} selected file(s)";
    public ObservableCollection<AttributeInputViewModel> Attributes { get; } = [new()];
    public NewFileAttribute[] Result { get; private set; } = [];
    public bool IsConfirmed { get; private set; }
    public event EventHandler? RequestClose;

    [ObservableProperty]
    private string? _errorMessage;

    [RelayCommand]
    private void Add() => Attributes.Add(new AttributeInputViewModel());

    [RelayCommand]
    private void Remove(AttributeInputViewModel row) => Attributes.Remove(row);

    [RelayCommand]
    private void Save()
    {
        ErrorMessage = null;
        if (Attributes.Count == 0)
        {
            ErrorMessage = "Add at least one attribute.";
            return;
        }

        for (var i = 0; i < Attributes.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(Attributes[i].Name))
            {
                ErrorMessage = $"Row {i + 1}: attribute name is required.";
                return;
            }
        }

        Result = Attributes.Select(x => new NewFileAttribute(x.Name.Trim(), x.Value)).Distinct().ToArray();
        IsConfirmed = true;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel() => RequestClose?.Invoke(this, EventArgs.Empty);
}

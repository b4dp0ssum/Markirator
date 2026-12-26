using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.ViewModels.Dialogs;
using Markirator.Core;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.Tagging;

public partial class TaggingHotkeysDialogViewModel : ViewModelBase, IDialogCloseSource
{
    private readonly IConfigurationRoot _configuration;
    private readonly string _settingsPath;

    public ObservableCollection<TaggingHotkeyRowViewModel> Hotkeys { get; }

    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private bool _isSaving;

    public bool IsConfirmed { get; private set; }
    public event EventHandler? RequestClose;

    public TaggingHotkeysDialogViewModel(IConfigurationRoot configuration, string? settingsPath = null)
    {
        _configuration = configuration;
        _settingsPath = settingsPath ?? AppPaths.SettingsPath;
        Hotkeys = new(TaggingHotkey.Load(configuration).Select(h => new TaggingHotkeyRowViewModel(h)));
    }

    [RelayCommand]
    private void Add() => Hotkeys.Add(new TaggingHotkeyRowViewModel());

    [RelayCommand]
    private void Remove(TaggingHotkeyRowViewModel row) => Hotkeys.Remove(row);

    public TaggingHotkey[]? Validate()
    {
        ErrorMessage = null;
        var used = TaggingHotkey.Presets.Select(h =>
        {
            TaggingHotkey.TryParse(h.Gesture, out var gesture);
            return gesture!;
        }).ToList();
        var result = new List<TaggingHotkey>();
        for (var i = 0; i < Hotkeys.Count; i++)
        {
            var row = Hotkeys[i];
            if (!TaggingHotkey.TryParse(row.Gesture, out var gesture))
            {
                ErrorMessage = $"Row {i + 1}: use Ctrl, Alt or Meta with a key, or F1–F24.";
                return null;
            }
            if (used.Any(g => TaggingHotkey.SameGesture(g, gesture!)))
            {
                ErrorMessage = $"Row {i + 1}: shortcut is duplicated or reserved for UserRate (Ctrl+1–5).";
                return null;
            }
            if (string.IsNullOrWhiteSpace(row.Name) || string.IsNullOrWhiteSpace(row.Value))
            {
                ErrorMessage = $"Row {i + 1}: tag name and value are required.";
                return null;
            }
            used.Add(gesture!);
            result.Add(new TaggingHotkey(gesture!.ToString(), row.Name.Trim(), row.Value.Trim()));
        }
        return result.ToArray();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var hotkeys = Validate();
        if (hotkeys == null)
            return;

        IsSaving = true;
        try
        {
            var doc = File.Exists(_settingsPath)
                ? JsonNode.Parse(await File.ReadAllTextAsync(_settingsPath))!.AsObject()
                : new JsonObject();
            var section = doc["ManualTagging"] as JsonObject ?? new JsonObject();
            section["Hotkeys"] = JsonSerializer.SerializeToNode(hotkeys);
            doc["ManualTagging"] = section;
            await File.WriteAllTextAsync(_settingsPath, doc.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            _configuration.Reload();
            IsConfirmed = true;
            RequestClose?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to save shortcuts: {ex.Message}";
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        if (!IsSaving)
            RequestClose?.Invoke(this, EventArgs.Empty);
    }
}

using CommunityToolkit.Mvvm.ComponentModel;

namespace Markirator.App.ViewModels.Tagging;

public partial class TaggingHotkeyRowViewModel : ObservableObject
{
    [ObservableProperty] private string _gesture = string.Empty;
    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _value = string.Empty;

    public TaggingHotkeyRowViewModel() { }

    public TaggingHotkeyRowViewModel(TaggingHotkey hotkey)
    {
        Gesture = hotkey.Gesture;
        Name = hotkey.Name;
        Value = hotkey.Value;
    }
}

using CommunityToolkit.Mvvm.ComponentModel;

namespace Markirator.App.ViewModels.Files;

public partial class AttributeInputViewModel : ViewModelBase
{
    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _value = string.Empty;
}

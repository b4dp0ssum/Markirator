using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Markirator.App.ViewModels;
using System;

namespace Markirator.App
{
    public class ViewLocator : IDataTemplate
    {
        public Control? Build(object? param)
        {
            if (param is null)
                return null;

            const string viewModelSuffix = "ViewModel";
            var viewName = param.GetType().Name;
            if (viewName.EndsWith(viewModelSuffix, StringComparison.Ordinal))
                viewName = viewName[..^viewModelSuffix.Length];

            var name = $"{typeof(Views.MainWindow).Namespace}.{viewName}";
            var type = typeof(ViewLocator).Assembly.GetType(name);

            if (type != null)
            {
                return (Control)Activator.CreateInstance(type)!;
            }

            return new TextBlock { Text = "Not Found: " + name };
        }

        public bool Match(object? data)
        {
            return data is ViewModelBase;
        }
    }
}

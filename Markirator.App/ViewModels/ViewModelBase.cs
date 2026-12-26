using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using CommunityToolkit.Mvvm.ComponentModel;
using Markirator.App.ViewModels.MainWindow;
using Markirator.App.Views;
using NLog;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels
{
    public class ViewModelBase : ObservableObject
    {
        private static readonly Logger _log = LogManager.GetCurrentClassLogger();

        /// <summary>
        /// Main application window: overlay host and StorageProvider source.
        /// Null if the application is not running in desktop mode or the window has not been created yet.
        /// </summary>
        protected static Window? MainWindow =>
            (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

        /// <summary>
        /// Shows a dialog in the main window overlay. Return immediately if there is no host:
        /// the caller will see an unconfirmed dialog and take no action.
        /// </summary>
        protected static Task ShowDialogAsync(OverlayDialog dialog)
        {
            if (MainWindow?.DataContext is not MainWindowViewModel owner)
            {
                _log.Warn("Cannot show dialog {Dialog}: main window is not available", dialog.GetType().Name);
                return Task.CompletedTask;
            }

            return owner.Dialogs.ShowAsync(dialog);
        }
    }

    public interface ICloseable
    {
        void Close();
    }
}

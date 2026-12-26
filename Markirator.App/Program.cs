using Avalonia;
using Markirator.Core;
using Microsoft.Extensions.Configuration;
using NLog;
using System;
using System.IO;

namespace Markirator.App
{
    internal sealed class Program
    {
        private static readonly Logger _log = LogManager.GetCurrentClassLogger();

        [STAThread]
        public static void Main(string[] args)
        {
            // Resolve configuration paths from the application directory: launching via a shortcut
            // with a different working directory or from another console directory must not break startup.
            var baseDirectory = AppContext.BaseDirectory;

            LogManager.Setup().LoadConfigurationFromFile(Path.Combine(baseDirectory, "nlog.config"));

            try
            {
                _log.Info("Application starting");

                // A single settings file next to the executable, also edited by the settings dialog.
                var config = LoadConfiguration();

                BuildAvaloniaApp(config).StartWithClassicDesktopLifetime(args);

                _log.Info("Application stopped");
            }
            catch (Exception ex)
            {
                _log.Fatal(ex, "Application terminated unexpectedly");
                throw;
            }
            finally
            {
                LogManager.Shutdown();
            }
        }

        internal static IConfigurationRoot LoadConfiguration()
            => new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile(AppPaths.SettingsFileName, optional: false, reloadOnChange: true)
                .Build();

        // Avalonia configuration, don't remove; also used by visual designer.
        public static AppBuilder BuildAvaloniaApp(IConfigurationRoot configuration)
            => AppBuilder.Configure<App>(() => new App(configuration))
                .UsePlatformDetect()
                .WithInterFont()
                .LogToTrace();
    }
}

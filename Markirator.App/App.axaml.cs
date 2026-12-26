using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core.Plugins;
using Avalonia.Markup.Xaml;
using Markirator.App.Services;
using Markirator.App.ViewModels.MainWindow;
using Markirator.App.ViewModels.Tagging;
using Markirator.App.Views;
using Markirator.Core;
using Markirator.Core.DataAccess;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NLog.Extensions.Logging;
using System;
using System.Linq;

namespace Markirator.App
{
    public partial class App : Application
    {
        private readonly IConfigurationRoot _configuration;
        private ServiceProvider? _serviceProvider;

        public App() : this(Program.LoadConfiguration())
        {
        }

        public App(IConfigurationRoot configuration)
        {
            _configuration = configuration;
        }

        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            var services = new ServiceCollection();

            services.AddLogging(logging =>
            {
                logging.ClearProviders();
                logging.AddNLog();
            });

            // Register configuration
            services.AddSingleton<IConfiguration>(_configuration);
            services.AddSingleton<IConfigurationRoot>(_configuration);
            services.Configure<AutoTagSettings>(_configuration.GetSection("AutoTag"));

            services.AddSingleton<MainWindowViewModel>();
            services.AddSingleton<IPathPicker, PathPicker>();
            services.AddCore();
            var serviceProvider = services.BuildServiceProvider();
            _serviceProvider = serviceProvider;

            // The database schema must exist before repositories are accessed
            serviceProvider.GetRequiredService<IDbInitializer>().Initialize();

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                // Avoid duplicate validations from both Avalonia and the CommunityToolkit.
                // More info: https://docs.avaloniaui.net/docs/guides/development-guides/data-validation#manage-validationplugins
                DisableAvaloniaDataAnnotationValidation();
                desktop.MainWindow = new MainWindow
                {
                    DataContext = serviceProvider.GetRequiredService<MainWindowViewModel>(),
                };

                // Singletons hold native resources (WD14/YOLO ONNX sessions, FaceONNX models,
                // the Qdrant gRPC channel): release them on Exit, not
                // ShutdownRequested, which a handler can cancel.
                desktop.Exit += OnExit;
            }

            base.OnFrameworkInitializationCompleted();
        }

        private void OnExit(object? sender, ControlledApplicationLifetimeExitEventArgs e)
        {
            if (sender is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.Exit -= OnExit;
            }

            var serviceProvider = _serviceProvider;
            _serviceProvider = null;

            try
            {
                serviceProvider?.Dispose();
            }
            catch (Exception ex)
            {
                // Resource cleanup failures must not prevent the application from exiting
                NLog.LogManager.GetCurrentClassLogger().Error(ex, "Failed to dispose service provider on exit");
            }
        }

        private void DisableAvaloniaDataAnnotationValidation()
        {
            // Get an array of plugins to remove
            var dataValidationPluginsToRemove =
                BindingPlugins.DataValidators.OfType<DataAnnotationsValidationPlugin>().ToArray();

            // remove each entry found
            foreach (var plugin in dataValidationPluginsToRemove)
            {
                BindingPlugins.DataValidators.Remove(plugin);
            }
        }
    }
}

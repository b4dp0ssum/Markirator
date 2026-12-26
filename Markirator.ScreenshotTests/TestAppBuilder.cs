using Avalonia;
using Avalonia.Headless;
using Microsoft.Extensions.Configuration;

[assembly: AvaloniaTestApplication(typeof(Markirator.ScreenshotTests.TestAppBuilder))]

namespace Markirator.ScreenshotTests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<ScreenshotApplication>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .UseSkia()
            .WithInterFont();
    }
}

public sealed class ScreenshotApplication : App.App
{
    public ScreenshotApplication() : base(new ConfigurationBuilder().Build())
    {
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // Keep the real App.axaml, fonts and themes, but never start production DI,
        // initialize a database or connect to external services in screenshot tests.
    }
}

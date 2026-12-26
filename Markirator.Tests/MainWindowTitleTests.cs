using Avalonia.Headless.NUnit;
using Markirator.App.ViewModels.MainWindow;
using Markirator.App.Views;
using Markirator.Core;
using Markirator.Core.GalleryManagement.Model;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public sealed class MainWindowTitleTests
{
    [Test]
    public void WindowTitle_IncludesApplicationAssemblyVersionWithoutRevision()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var viewModel = CreateViewModel(configuration);
        var version = typeof(App.App).Assembly.GetName().Version!;

        // Act
        var title = viewModel.WindowTitle;

        // Assert
        Assert.That(title, Is.EqualTo($"Markirator v{version.Major}.{version.Minor}.{version.Build} - Gallery Manager"));
    }

    [AvaloniaTest]
    public void MainWindow_BindsTitleToViewModel()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var viewModel = CreateViewModel(configuration);
        var window = new MainWindow();

        try
        {
            // Act
            window.DataContext = viewModel;

            // Assert
            Assert.That(window.Title, Is.EqualTo(viewModel.WindowTitle));
        }
        finally
        {
            window.Close();
        }
    }

    private static MainWindowViewModel CreateViewModel(IConfigurationRoot configuration)
    {
        var service = Substitute.For<IMarkiratorService>();
        service.GetAllGalleries().Returns(Task.FromResult(Array.Empty<Gallery>()));
        service.GetAllTags().Returns(Task.FromResult(Array.Empty<string>()));

        return new MainWindowViewModel(service, configuration);
    }
}

using Markirator.App.Views;
using Markirator.App.Views.Controls;
using System.Reflection;

namespace Markirator.Tests;

[TestFixture]
public class XamlCompilationTests
{
    [TestCase(typeof(App.App))]
    [TestCase(typeof(MainWindow))]
    [TestCase(typeof(FileSearchDialog))]
    [TestCase(typeof(ClipGroupingDialog))]
    [TestCase(typeof(PerceptualGroupingDialog))]
    [TestCase(typeof(SettingsDialog))]
    [TestCase(typeof(SetEditorDialog))]
    [TestCase(typeof(SelectSetDialog))]
    [TestCase(typeof(AddAttributesDialog))]
    [TestCase(typeof(AttributeEditorDialog))]
    [TestCase(typeof(AutoTagDialog))]
    [TestCase(typeof(ConfirmDialog))]
    [TestCase(typeof(ErrorDialog))]
    [TestCase(typeof(GalleryEditorDialog))]
    [TestCase(typeof(ImportToXnViewDialog))]
    [TestCase(typeof(ImportFromXnViewDialog))]
    [TestCase(typeof(LlmDescribeDialog))]
    [TestCase(typeof(ReindexDialog))]
    [TestCase(typeof(RestoreDialog))]
    [TestCase(typeof(TaggingHotkeysDialog))]
    [TestCase(typeof(YoloTagDialog))]
    [TestCase(typeof(DialogOverlayHost))]
    [TestCase(typeof(DialogActions))]
    [TestCase(typeof(ProcessingDialogActions))]
    public void ApplicationAssembly_ContainsPrecompiledXaml(Type viewType)
    {
        // Arrange
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        // Act
        var populate = viewType.GetMethod("!XamlIlPopulate", flags);

        // Assert
        Assert.That(populate, Is.Not.Null,
            $"The {viewType.FullName} XAML was not compiled into {viewType.Assembly.Location}. " +
            "Rebuild Markirator.App with Avalonia XAML compilation enabled.");
    }
}

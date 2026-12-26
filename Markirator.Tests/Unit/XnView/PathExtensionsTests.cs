using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;

namespace Markirator.Tests.Unit.XnView;

/// <summary>
/// Unit tests for converting file system paths to XnView paths.
/// </summary>
[TestFixture]
public class PathExtensionsTests
{
    [Test]
    public void GetXnViewFolderPath_ShouldBuildRelativePath()
    {
        var result = PathExtensions.GetXnViewFolderPath(@"D:\Photos\2024\summer\img.jpg", @"D:\Photos");

        Assert.That(result, Is.EqualTo("@2024/summer/"));
    }

    [TestCase(@"d:\photos", TestName = "GetXnViewFolderPath_CatalogInLowerCase")]
    [TestCase(@"D:\PHOTOS", TestName = "GetXnViewFolderPath_CatalogInUpperCase")]
    public void GetXnViewFolderPath_ShouldIgnoreCatalogPathCase(string imagesCatalogPath)
    {
        // The user enters the image directory manually, while the file path comes from the index:
        // casing differences are normal and must not cause import to fail
        var result = PathExtensions.GetXnViewFolderPath(@"D:\Photos\2024\summer\img.jpg", imagesCatalogPath);

        Assert.That(result, Is.EqualTo("@2024/summer/"));
    }

    [Test]
    public void GetXnViewFolderPath_ShouldReturnNullWhenFileIsOutsideCatalog()
    {
        var result = PathExtensions.GetXnViewFolderPath(@"E:\other\img.jpg", @"D:\Photos");

        Assert.That(result, Is.Null);
    }
}

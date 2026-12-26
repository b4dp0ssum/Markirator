using LinqToDB;
using LinqToDB.Data;
using Markirator.Core.DataAccess;
using Markirator.Core.UseCases;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Complex.FilterFilesByTags;
using Markirator.Core.UseCases.FileAttributes.GetAllTags;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using CoreDirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using CoreFileAttribute = Markirator.Core.GalleryManagement.Model.FileAttribute;
using CoreFileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;
using CoreGallery = Markirator.Core.GalleryManagement.Model.Gallery;
using LlmConstants = Markirator.Core.UseCases.Complex.GenerateDescriptionsLlm.Constants;
using WdConstants = Markirator.Core.UseCases.Complex.GenerateTagsWD.Constants;

namespace Markirator.Tests.Integration.TagFiltering;

/// <summary>
/// Integration tests for file tag filtering and the autocomplete tag dictionary.
/// </summary>
[TestFixture]
public class TagFilteringIntegrationTests
{
    private const string ManualTagName = "Manual";

    private string _testDir = null!;
    private ServiceProvider _serviceProvider = null!;
    private IFilterFilesByTags_UseCase _filterUseCase = null!;
    private IGetAllTags_UseCase _tagsUseCase = null!;

    private Guid _catFileId;
    private Guid _catOutdoorsFileId;
    private Guid _dogFileId;
    private string _catPath = null!;
    private string _catOutdoorsPath = null!;
    private string _dogPath = null!;

    [SetUp]
    public void Setup()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"markirator_tags_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);

        var services = new ServiceCollection();
        services.AddLogging(x => x.SetMinimumLevel(LogLevel.Warning));
        services.AddDataAccessWithDbPath(Path.Combine(_testDir, "test_tags.db"));
        services.AddUseCases();

        _serviceProvider = services.BuildServiceProvider();
        _serviceProvider.GetRequiredService<IDbInitializer>().Initialize();

        var scope = _serviceProvider.CreateScope();
        _filterUseCase = scope.ServiceProvider.GetRequiredService<IFilterFilesByTags_UseCase>();
        _tagsUseCase = scope.ServiceProvider.GetRequiredService<IGetAllTags_UseCase>();

        SeedIndex();
    }

    [TearDown]
    public void TearDown()
    {
        _serviceProvider?.Dispose();

        if (Directory.Exists(_testDir))
        {
            try
            {
                Directory.Delete(_testDir, true);
            }
            catch
            {
                // Ignore deletion errors
            }
        }
    }

    /// <summary>
    /// A gallery with three files: "cat", "cat" + "outdoors", and "dog".
    /// The dog file also has an LLM description, which must not be treated as a tag.
    /// </summary>
    private void SeedIndex()
    {
        var galleryId = Guid.NewGuid();
        var directoryId = Guid.NewGuid();

        var gallery = CoreGallery.Build(galleryId, "TagsGallery", null, _testDir);
        var directory = CoreDirectoryInfo.BuildNew(galleryId, _testDir);
        directory.Id = directoryId;

        _catPath = Path.Combine(_testDir, "cat.jpg");
        _catOutdoorsPath = Path.Combine(_testDir, "cat_outdoors.jpg");
        _dogPath = Path.Combine(_testDir, "dog.jpg");

        _catFileId = Guid.NewGuid();
        _catOutdoorsFileId = Guid.NewGuid();
        _dogFileId = Guid.NewGuid();

        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();

        db.Insert(gallery);
        db.Insert(directory);
        db.Insert(CoreFileInfo.Build(_catFileId, directoryId, _catPath));
        db.Insert(CoreFileInfo.Build(_catOutdoorsFileId, directoryId, _catOutdoorsPath));
        db.Insert(CoreFileInfo.Build(_dogFileId, directoryId, _dogPath));

        db.Insert(CoreFileAttribute.Build(null, _catFileId, WdConstants.WdTagName, "cat"));
        db.Insert(CoreFileAttribute.Build(null, _catOutdoorsFileId, WdConstants.WdTagName, "cat"));
        db.Insert(CoreFileAttribute.Build(null, _catOutdoorsFileId, WdConstants.WdTagName, "outdoors"));
        db.Insert(CoreFileAttribute.Build(null, _dogFileId, ManualTagName, "dog"));
        db.Insert(CoreFileAttribute.Build(
            null,
            _dogFileId,
            LlmConstants.LlmDescriptionName,
            "A dog running across a green field"));
    }

    [Test]
    public async Task FilterByDirectoryIncludesDescendantsButNotSiblingsOrOtherGalleries()
    {
        var (_, rootId, rootFile, nestedFile, _) = SeedScopedIndex();

        var files = await _filterUseCase.Execute(
            new([], "cat", DirectoryId: rootId), CancellationToken.None);

        Assert.That(files.Select(f => f.Id), Is.EquivalentTo(new[] { rootFile, nestedFile }));
    }

    [Test]
    public async Task ScopedNotIncludesOnlyUntaggedFilesInsideSubtree()
    {
        var (_, rootId, _, _, untaggedFile) = SeedScopedIndex();

        var files = await _filterUseCase.Execute(
            new([], "NOT cat", DirectoryId: rootId), CancellationToken.None);

        Assert.That(files.Select(f => f.Id), Is.EqualTo(new[] { untaggedFile }));
    }

    [Test]
    public async Task FilterByGalleryExcludesOtherGalleries()
    {
        var (galleryId, _, rootFile, nestedFile, _) = SeedScopedIndex();

        var files = await _filterUseCase.Execute(
            new([], "cat", GalleryId: galleryId), CancellationToken.None);

        Assert.That(files, Has.Length.EqualTo(3));
        Assert.That(files.Select(f => f.Id), Does.Contain(rootFile).And.Contain(nestedFile));
    }

    [Test]
    public async Task MissingDirectoryDoesNotFallBackToGlobalSearch()
    {
        var files = await _filterUseCase.Execute(
            new([], "NOT unknown", DirectoryId: Guid.NewGuid()), CancellationToken.None);

        Assert.That(files, Is.Empty);
    }

    private (Guid GalleryId, Guid RootId, Guid RootFile, Guid NestedFile, Guid UntaggedFile) SeedScopedIndex()
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        var galleryId = Guid.NewGuid();
        var otherGalleryId = Guid.NewGuid();
        var galleryRoot = Path.Combine(_testDir, "scoped");
        var rootPath = Path.Combine(galleryRoot, "photos");
        db.Insert(CoreGallery.Build(galleryId, "Scoped", null, galleryRoot));
        db.Insert(CoreGallery.Build(otherGalleryId, "Other", null, galleryRoot));

        var root = CoreDirectoryInfo.BuildNew(galleryId, rootPath);
        var nested = CoreDirectoryInfo.BuildNew(galleryId, Path.Combine(rootPath, "child", "deep"));
        // A shared text prefix does not make a neighboring folder a descendant.
        var sibling = CoreDirectoryInfo.BuildNew(galleryId, rootPath + "-other");
        var other = CoreDirectoryInfo.BuildNew(otherGalleryId, rootPath);
        foreach (var directory in new[] { root, nested, sibling, other })
            db.Insert(directory);

        Guid AddFile(CoreDirectoryInfo directory, string name, bool tagged)
        {
            var file = CoreFileInfo.Build(Guid.NewGuid(), directory.Id, Path.Combine(directory.Path, name));
            db.Insert(file);
            if (tagged)
                db.Insert(CoreFileAttribute.Build(null, file.Id, ManualTagName, "cat"));
            return file.Id;
        }

        var rootFile = AddFile(root, "cat.jpg", true);
        var nestedFile = AddFile(nested, "nested.jpg", true);
        var untaggedFile = AddFile(nested, "untagged.jpg", false);
        AddFile(sibling, "sibling.jpg", true);
        AddFile(other, "other.jpg", true);
        return (galleryId, root.Id, rootFile, nestedFile, untaggedFile);
    }

    [Test]
    public async Task FilterFilesByTags_ShouldReturnFilesWithTag()
    {
        var files = await _filterUseCase.Execute(new FilterFilesByTags_Params(["cat"]), CancellationToken.None);

        Assert.That(files.Select(f => f.Id), Is.EquivalentTo(new[] { _catFileId, _catOutdoorsFileId }));
    }

    [Test]
    public async Task FilterFilesByTags_ShouldRequireAllTags()
    {
        var files = await _filterUseCase.Execute(new FilterFilesByTags_Params(["cat", "outdoors"]), CancellationToken.None);

        Assert.That(files.Select(f => f.Id), Is.EqualTo(new[] { _catOutdoorsFileId }));
    }

    [Test]
    public async Task FilterFilesByTags_ShouldIgnoreTagCase()
    {
        var files = await _filterUseCase.Execute(new FilterFilesByTags_Params(["CaT"]), CancellationToken.None);

        Assert.That(files.Select(f => f.Id), Is.EquivalentTo(new[] { _catFileId, _catOutdoorsFileId }));
    }

    [Test]
    public async Task FilterFilesByTags_ShouldFindFilesTaggedManually()
    {
        var files = await _filterUseCase.Execute(new FilterFilesByTags_Params(["dog"]), CancellationToken.None);

        Assert.That(files.Select(f => f.Id), Is.EqualTo(new[] { _dogFileId }));
    }

    [Test]
    public async Task FilterFilesByTags_ShouldNotMatchLlmDescriptions()
    {
        var files = await _filterUseCase.Execute(
            new FilterFilesByTags_Params(["A dog running across a green field"]),
            CancellationToken.None);

        Assert.That(files, Is.Empty, "Описание от LLM тэгом не является");
    }

    [Test]
    public async Task FilterFilesByTags_ShouldReturnNothingForUnknownTag()
    {
        var files = await _filterUseCase.Execute(new FilterFilesByTags_Params(["parrot"]), CancellationToken.None);

        Assert.That(files, Is.Empty);
    }

    [Test]
    public async Task FilterFilesByTags_ShouldReturnNothingForEmptyQuery()
    {
        var files = await _filterUseCase.Execute(new FilterFilesByTags_Params(["   "]), CancellationToken.None);

        Assert.That(files, Is.Empty, "Пустой запрос не должен возвращать весь индекс");
    }

    [Test]
    public async Task GetAllTags_ShouldReturnDistinctTagsWithoutDescriptions()
    {
        var tags = await _tagsUseCase.Execute(new EmptyParams(), CancellationToken.None);

        Assert.That(tags, Is.EqualTo(new[] { "cat", "dog", "outdoors" }));
    }

    [TestCase("cat OR dog", 3)]
    [TestCase("cat, outdoors", 1)]
    [TestCase("cat AND NOT outdoors", 1)]
    [TestCase("(cat OR dog) AND outdoors", 1)]
    [TestCase("dog OR cat AND outdoors", 2)]
    [TestCase("NOT (cat OR dog)", 0)]
    [TestCase("NOT NOT cat", 2)]
    [TestCase("NOT parrot", 3)]
    [TestCase("cat or DOG", 3)]
    [TestCase("cat OR cat", 2)]
    [TestCase("parrot AND cat OR dog", 1)]
    [TestCase("\"cat\" AND \"outdoors\"", 1)]
    [TestCase("", 0)]
    [TestCase("   ", 0)]
    public async Task TagExpression_ShouldApplyBooleanOperators(string expression, int count)
    {
        var files = await _filterUseCase.Execute(new FilterFilesByTags_Params([], expression), CancellationToken.None);
        Assert.That(files, Has.Length.EqualTo(count));
        Assert.That(files.Select(f => f.Id).Distinct().Count(), Is.EqualTo(count));
    }

    [Test]
    public async Task TagExpression_NotShouldIncludeFilesWithoutTags()
    {
        var id = Guid.NewGuid();
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        var directoryId = db.GetTable<CoreDirectoryInfo>().First().Id;
        db.Insert(CoreFileInfo.Build(id, directoryId, Path.Combine(_testDir, "untagged.jpg")));

        var files = await _filterUseCase.Execute(new FilterFilesByTags_Params([], "NOT (cat OR dog)"), CancellationToken.None);
        Assert.That(files.Select(f => f.Id), Is.EqualTo(new[] { id }));
    }

    [TestCase("AND")]
    [TestCase("cat OR")]
    [TestCase("cat AND AND dog")]
    [TestCase("(cat OR dog")]
    [TestCase("cat)")]
    [TestCase("()")]
    [TestCase("\"cat")]
    [TestCase("\"\"")]
    [TestCase("\"cat\" dog")]
    [TestCase("cat,")]
    [TestCase("NOT")]
    [TestCase("@")]
    [TestCase("@ = 1")]
    [TestCase("@\"\"")]
    [TestCase("@User_Rate =")]
    [TestCase("@User_Rate = AND cat")]
    [TestCase("@User_Rate == 1")]
    [TestCase("@User_Rate = 1 = 2")]
    public void TagExpression_ShouldRejectInvalidSyntax(string expression)
    {
        Assert.ThrowsAsync<FormatException>(async () =>
            await _filterUseCase.Execute(new FilterFilesByTags_Params([], expression), CancellationToken.None));
    }

    [TestCase("black cat")]
    [TestCase("AND")]
    [TestCase("cat,dog")]
    [TestCase("cat (outdoors)")]
    [TestCase("say \"hello\"")]
    [TestCase(@"path\tag")]
    [TestCase("@User_Rate")]
    [TestCase("a=b")]
    public async Task TagExpression_ShouldSupportLiteralTags(string tag)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        db.Insert(CoreFileAttribute.Build(null, _dogFileId, ManualTagName, tag));

        var files = await _filterUseCase.Execute(
            new FilterFilesByTags_Params([], Markirator.Core.UseCases.Tools.Tags.TagQuerySyntax.QuoteTag(tag)),
            CancellationToken.None);
        Assert.That(files.Select(f => f.Id), Is.EqualTo(new[] { _dogFileId }));
    }

    [TestCase("@User_Rate", 2)]
    [TestCase("NOT @User_Rate", 1)]
    [TestCase("@user_RATE = 1", 1)]
    [TestCase("@User_Rate=2", 1)]
    [TestCase("@User_Rate = \"1\"", 1)]
    [TestCase("@User_Rate = 3", 0)]
    [TestCase("@User_Rate AND cat", 1)]
    [TestCase("cat AND NOT @User_Rate", 1)]
    [TestCase("(@User_Rate = 1 OR dog) AND NOT outdoors", 2)]
    [TestCase("@Unknown", 0)]
    [TestCase("NOT @Unknown", 3)]
    [TestCase("@LLM_Description", 1)]
    [TestCase("@LLM_Description = \"A dog running across a green field\"", 1)]
    [TestCase("@User_Rate = 1 AND @User_Rate = 2", 0)]
    public async Task AttributeExpression_ShouldMatchNameAndValueOnSameAttribute(string expression, int count)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        db.Insert(CoreFileAttribute.Build(null, _catFileId, "User_Rate", "1"));
        db.Insert(CoreFileAttribute.Build(null, _catFileId, "User_Rate", "1"));
        db.Insert(CoreFileAttribute.Build(null, _dogFileId, "User_Rate", "2"));
        db.Insert(CoreFileAttribute.Build(null, _dogFileId, "Other_Rate", "1"));

        var files = await _filterUseCase.Execute(new([], expression), CancellationToken.None);

        Assert.That(files, Has.Length.EqualTo(count));
        if (expression.Equals("@user_RATE = 1", StringComparison.Ordinal))
            Assert.That(files.Single().Id, Is.EqualTo(_catFileId));
    }

    [TestCase("@\"Rate AND score\" = \"Low OR high\"")]
    [TestCase("@\"Rate AND score\" = \"low or HIGH\"")]
    [TestCase("@\"Rate AND score\"")]
    [TestCase("@Empty = \"\"")]
    [TestCase("@Empty")]
    [TestCase("@Null")]
    public async Task AttributeExpression_ShouldSupportQuotedNamesValuesAndEmptyAttributes(string expression)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        db.Insert(CoreFileAttribute.Build(null, _dogFileId, "Rate AND score", "Low OR high"));
        db.Insert(CoreFileAttribute.Build(null, _dogFileId, "Empty", ""));
        db.Insert(CoreFileAttribute.Build(null, _dogFileId, "Null", null!));

        var files = await _filterUseCase.Execute(new([], expression), CancellationToken.None);

        Assert.That(files.Select(f => f.Id), Is.EqualTo(new[] { _dogFileId }));
    }

    [Test]
    public async Task MissingAttribute_ShouldIncludeUntaggedFilesAndRespectDirectoryScope()
    {
        var (_, rootId, rootFile, nestedFile, untaggedFile) = SeedScopedIndex();
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        db.Insert(CoreFileAttribute.Build(null, rootFile, "User_Rate", "1"));

        var files = await _filterUseCase.Execute(
            new([], "NOT @User_Rate", DirectoryId: rootId), CancellationToken.None);

        Assert.That(files.Select(f => f.Id), Is.EquivalentTo(new[] { nestedFile, untaggedFile }));
    }

    [Test]
    public void TagExpression_ShouldObserveCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await _filterUseCase.Execute(new FilterFilesByTags_Params([], "cat OR dog"), cts.Token));
    }
}

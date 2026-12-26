using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.MainWindow;
using Markirator.Core;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Complex.FilterFilesByTags;
using Markirator.Core.UseCases.Files.GetFileInfosForDirectory;
using Microsoft.Extensions.Configuration;
using System.Reflection;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests;

[TestFixture]
public class SearchNavigationViewModelTests
{
    [TestCase(true)]
    [TestCase(false)]
    public async Task ChangingNodeClearsFilterAndAllowsFilteringAgain(bool isGallery)
    {
        var (vm, store) = Create();
        vm.SelectedGallery = Node("first", true);
        vm.SearchQuery = "cat";
        await vm.FilterByTagsCommand.ExecuteAsync(null);
        Assert.That(vm.IsSearchMode, Is.True);

        vm.SelectedGallery = Node("second", isGallery);

        Assert.That(vm.SearchQuery, Is.Empty);
        Assert.That(vm.SearchStatus, Is.Empty);
        Assert.That(vm.IsSearchMode, Is.False);
        Assert.That(vm.Files.Single().FilePath, Is.EqualTo(@"C:\second\image.jpg"));
        Assert.That(vm.FilterByTagsCommand.CanExecute(null), Is.False);

        vm.SearchQuery = "dog";
        store.FilterResult = Task.FromResult(new[] { Image(@"C:\second\dog.jpg") });
        await vm.FilterByTagsCommand.ExecuteAsync(null);
        Assert.That(vm.Files.Single().FilePath, Is.EqualTo(@"C:\second\dog.jpg"));
        Assert.That(store.LastFilter!.GalleryId, Is.EqualTo(isGallery ? vm.SelectedGallery.Id : (Guid?)null));
        Assert.That(store.LastFilter.DirectoryId, Is.EqualTo(isGallery ? (Guid?)null : vm.SelectedGallery.Id));

        vm.ClearSearchCommand.Execute(null);
        Assert.That(vm.Files.Single().FilePath, Is.EqualTo(@"C:\second\image.jpg"));
        Assert.That(vm.IsSearchMode, Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task LateFilterCannotRestoreResultsAfterNavigationOrReset(bool reset)
    {
        var (vm, store) = Create();
        vm.SelectedGallery = Node("first", true);
        vm.SearchQuery = "cat";
        var oldFilter = new TaskCompletionSource<FileInfo[]>();
        store.FilterResult = oldFilter.Task;
        var pending = vm.FilterByTagsCommand.ExecuteAsync(null);

        if (reset)
            vm.ClearSearchCommand.Execute(null);
        else
            vm.SelectedGallery = Node("second", false);

        Assert.That(vm.IsSearching, Is.False);
        oldFilter.SetResult([Image(@"C:\first\old-result.jpg")]);
        await pending;

        Assert.That(vm.Files.Single().FilePath,
            Is.EqualTo(reset ? @"C:\first\image.jpg" : @"C:\second\image.jpg"));
        Assert.That(vm.IsSearchMode, Is.False);
        Assert.That(vm.SearchStatus, Is.Empty);
        Assert.That(vm.SearchQuery, Is.Empty);
    }

    [Test]
    public async Task OldFilterCompletionDoesNotUnlockNewSearch()
    {
        var (vm, store) = Create();
        vm.SelectedGallery = Node("first", true);
        vm.SearchQuery = "cat";
        var oldFilter = new TaskCompletionSource<FileInfo[]>();
        store.FilterResult = oldFilter.Task;
        var oldPending = vm.FilterByTagsCommand.ExecuteAsync(null);

        vm.SelectedGallery = Node("second", false);
        vm.SearchQuery = "dog";
        var newFilter = new TaskCompletionSource<FileInfo[]>();
        store.FilterResult = newFilter.Task;
        var newPending = vm.FilterByTagsCommand.ExecuteAsync(null);

        oldFilter.SetResult([Image(@"C:\first\cat.jpg")]);
        await oldPending;
        Assert.That(vm.IsSearching, Is.True);
        Assert.That(vm.SearchStatus, Is.EqualTo("Filtering by tags..."));

        newFilter.SetResult([Image(@"C:\second\dog.jpg")]);
        await newPending;
        Assert.That(vm.IsSearching, Is.False);
        Assert.That(vm.Files.Single().FilePath, Is.EqualTo(@"C:\second\dog.jpg"));
    }

    [Test]
    public async Task LateDirectoryLoadCannotOverwriteFilterResults()
    {
        var (vm, store) = Create();
        var load = new TaskCompletionSource<FileInfo[]>();
        store.DirectoryResult = load.Task;
        vm.SelectedGallery = Node("first", true);
        vm.SearchQuery = "cat";
        await vm.FilterByTagsCommand.ExecuteAsync(null);

        load.SetResult([Image(@"C:\first\late.jpg")]);

        Assert.That(vm.IsSearchMode, Is.True);
        Assert.That(vm.Files.Single().FilePath, Is.EqualTo(@"C:\filtered\cat.jpg"));
    }

    private static GalleryNodeViewModel Node(string name, bool isGallery) =>
        new(name, $@"C:\{name}", isGallery, Guid.NewGuid());

    private static FileInfo Image(string path) => new() { Id = Guid.NewGuid(), FilePath = path };

    private static (MainWindowViewModel Vm, SearchServiceProxy Store) Create()
    {
        var service = DispatchProxy.Create<IMarkiratorService, SearchServiceProxy>();
        return (new MainWindowViewModel(service, new ConfigurationBuilder().Build())
        {
            IsPreviewVisible = false
        }, (SearchServiceProxy)service);
    }

    public class SearchServiceProxy : DispatchProxy
    {
        public Task<FileInfo[]> FilterResult { get; set; } =
            Task.FromResult(new[] { Image(@"C:\filtered\cat.jpg") });
        public Task<FileInfo[]>? DirectoryResult { get; set; }
        public FilterFilesByTags_Params? LastFilter { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod!.Name switch
        {
            nameof(IMarkiratorService.GetAllGalleries) => Task.FromResult(Array.Empty<Gallery>()),
            nameof(IMarkiratorService.GetSets) => Task.FromResult(Array.Empty<ImageSet>()),
            nameof(IMarkiratorService.GetAllTags) => Task.FromResult(Array.Empty<string>()),
            nameof(IMarkiratorService.GetAttributeCountsByFileIds) => Task.FromResult(new Dictionary<Guid, int>()),
            nameof(IMarkiratorService.FilterFilesByTags) => Filter((FilterFilesByTags_Params)args![0]!),
            nameof(IMarkiratorService.GetRootFileInfosForGallery) => DirectoryResult ?? Task.FromResult(new[]
            {
                Image(((GetFileInfosForDirectory_Params)args![0]!).GalleryRootPath + @"\image.jpg")
            }),
            _ => throw new NotSupportedException(targetMethod.Name)
        };

        private Task<FileInfo[]> Filter(FilterFilesByTags_Params request)
        {
            LastFilter = request;
            return FilterResult;
        }
    }
}

using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.MainWindow;
using Markirator.App.ViewModels.Tagging;
using Markirator.Core;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.FileAttributes.CreateOrUpdateFileAttribute;
using Markirator.Core.UseCases.FileAttributes.DeleteFileAttributesByIds;
using Markirator.Core.UseCases.FileAttributes.GetFileAttributes;
using Microsoft.Extensions.Configuration;
using System.Reflection;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests;

[TestFixture]
public class ManualTaggingViewModelTests
{
    [Test]
    public async Task RatingReplacesOldValuesAndAdvancesOnlyAfterSaving()
    {
        var (vm, store, current, next) = Create();
        store.Attributes.Add(FileAttribute.Build(null, current.Id, "UserRate", "2"));
        store.Attributes.Add(FileAttribute.Build(null, current.Id, "UserRate", "3"));
        store.SaveGate = new TaskCompletionSource();

        var pending = vm.ApplyManualTagAsync(TaggingHotkey.Presets[4], [current, next]);
        Assert.That(vm.SelectedFile, Is.SameAs(current));
        Assert.That(vm.IsApplyingManualTag, Is.True);
        Assert.That(vm.CanApplyManualTag, Is.False);
        store.SaveGate.SetResult();
        await pending;

        Assert.That(store.Attributes.Select(a => a.Value), Is.EqualTo(new[] { "5" }));
        Assert.That(vm.SelectedFile, Is.SameAs(next));
        Assert.That(current.AttributeCount, Is.EqualTo(1));
        Assert.That(vm.IsApplyingManualTag, Is.False);
    }

    [Test]
    public async Task CustomTagsKeepOtherValuesAndDoNotDuplicateExistingPair()
    {
        var (vm, store, current, _) = Create();
        store.Attributes.Add(FileAttribute.Build(null, current.Id, "Manual_Tag", "cat"));
        var hotkey = new TaggingHotkey("Alt+D", "Manual_Tag", "dog");
        await vm.ApplyManualTagAsync(hotkey, [current]);
        await vm.ApplyManualTagAsync(hotkey, [current]);

        Assert.That(store.Attributes.Select(a => a.Value), Is.EquivalentTo(new[] { "cat", "dog" }));
        Assert.That(vm.SelectedFile, Is.SameAs(current));
        Assert.That(vm.Attributes, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task ChangingSelectionDuringSaveDoesNotJumpOverUsersSelection()
    {
        var (vm, store, current, next) = Create();
        var other = Image(@"C:\photos\other.jpg");
        vm.Files.Add(other);
        store.SaveGate = new TaskCompletionSource();
        var pending = vm.ApplyManualTagAsync(TaggingHotkey.Presets[0], [current, next, other]);
        vm.SelectedFile = other;
        store.SaveGate.SetResult();
        await pending;

        Assert.That(vm.SelectedFile, Is.SameAs(other));
        Assert.That(store.Attributes.Single().FileInfoId, Is.EqualTo(current.Id));
    }

    private static (MainWindowViewModel Vm, TaggingServiceProxy Store, FileInfoViewModel Current, FileInfoViewModel Next) Create()
    {
        var service = DispatchProxy.Create<IMarkiratorService, TaggingServiceProxy>();
        var store = (TaggingServiceProxy)service;
        var vm = new MainWindowViewModel(service, new ConfigurationBuilder().Build()) { IsPreviewVisible = false };
        var current = Image(@"C:\photos\first.jpg");
        var next = Image(@"C:\photos\next.jpg");
        vm.Files.Add(current);
        vm.Files.Add(next);
        vm.SelectedFile = current;
        return (vm, store, current, next);
    }

    private static FileInfoViewModel Image(string path) => new(new FileInfo { Id = Guid.NewGuid(), FilePath = path });

    public class TaggingServiceProxy : DispatchProxy
    {
        public List<FileAttribute> Attributes { get; } = [];
        public TaskCompletionSource? SaveGate { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod!.Name switch
        {
            nameof(IMarkiratorService.GetAllGalleries) => Task.FromResult(Array.Empty<Gallery>()),
            nameof(IMarkiratorService.GetAllTags) => Task.FromResult(Array.Empty<string>()),
            nameof(IMarkiratorService.GetFileAttributes) => Task.FromResult(Attributes
                .Where(a => a.FileInfoId == ((GetFileAttributes_Params)args![0]!).FileInfoId).ToArray()),
            nameof(IMarkiratorService.CreateOrUpdateFileAttribute) => Save((CreateOrUpdateFileAttribute_Params)args![0]!),
            nameof(IMarkiratorService.DeleteFileAttributesByIds) => Delete((DeleteFileAttributesByIds_Params)args![0]!),
            _ => throw new NotSupportedException(targetMethod.Name)
        };

        private async Task<FileAttribute> Save(CreateOrUpdateFileAttribute_Params request)
        {
            if (SaveGate != null)
                await SaveGate.Task;
            var attribute = FileAttribute.Build(request.Id, request.FileInfoId, request.Name, request.Value);
            Attributes.RemoveAll(a => a.Id == attribute.Id);
            Attributes.Add(attribute);
            return attribute;
        }

        private Task Delete(DeleteFileAttributesByIds_Params request)
        {
            Attributes.RemoveAll(a => request.FileAttributeIds.Contains(a.Id));
            return Task.CompletedTask;
        }
    }
}

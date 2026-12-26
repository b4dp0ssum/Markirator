using CommunityToolkit.Mvvm.ComponentModel;
using Markirator.Core.GalleryManagement.Model;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Markirator.App.ViewModels.Sets;

public partial class SetNodeViewModel(ImageSet set, string fullPath) : ViewModelBase
{
    public Guid Id { get; } = set.Id;
    public Guid GalleryId { get; } = set.GalleryId;
    public Guid? ParentId { get; } = set.ParentId;
    public string Name { get; } = set.Name;
    public string FullPath { get; } = fullPath;
    public ObservableCollection<SetNodeViewModel> Children { get; } = [];
    public bool IsLeaf => Children.Count == 0;

    [ObservableProperty]
    private bool _isExpanded = true;

    [ObservableProperty]
    private bool _isDropTarget;

    public static SetNodeViewModel[] BuildTree(IEnumerable<ImageSet> sets)
    {
        var all = sets.ToArray();
        var children = all.Where(x => x.ParentId.HasValue).ToLookup(x => x.ParentId!.Value);
        return all.Where(x => x.ParentId == null).Select(x => Build(x, x.Name)).ToArray();

        SetNodeViewModel Build(ImageSet set, string path)
        {
            var node = new SetNodeViewModel(set, path);
            foreach (var child in children[set.Id].OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                node.Children.Add(Build(child, $"{path} / {child.Name}"));
            return node;
        }
    }

    public IEnumerable<SetNodeViewModel> DescendantsAndSelf() =>
        new[] { this }.Concat(Children.SelectMany(x => x.DescendantsAndSelf()));
}

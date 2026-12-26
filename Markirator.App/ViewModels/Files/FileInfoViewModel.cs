using CommunityToolkit.Mvvm.ComponentModel;
using Markirator.Core.UseCases.Tools.ImageGrouping;
using System;
using System.IO;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;


namespace Markirator.App.ViewModels.Files
{
    public partial class FileInfoViewModel : ObservableObject
    {
        private readonly FileInfo _source;

        public string Name { get; }

        public Guid Id => _source.Id;

        public string FilePath => _source.FilePath;

        /// <summary>
        /// File relevance to the search query. Empty when the file is not shown as a search result.
        /// </summary>
        public string ScoreText { get; }

        /// <summary>
        /// Description used to find the file
        /// </summary>
        public string? Description { get; }

        public string GroupName { get; } = string.Empty;

        public string GroupDetails { get; } = string.Empty;

        // Numeric order so Group 10 does not precede Group 2.
        public int GroupOrder { get; } = int.MaxValue;

        /// <summary>
        /// A search result may not belong to any gallery, in which case its attributes are unavailable
        /// </summary>
        public bool IsIndexed => _source.Id != Guid.Empty;

        [ObservableProperty]
        private int _attributeCount;

        // CTOR
        public FileInfoViewModel(FileInfo source)
        {
            _source = source;
            this.Name = Path.GetFileName(source.FilePath);
            this.ScoreText = string.Empty;
        }

        public FileInfoViewModel(FileInfo source, ImageGroup group, int groupOrder) : this(source)
        {
            GroupName = group.Name;
            GroupOrder = groupOrder;
            GroupDetails = string.IsNullOrEmpty(group.Description)
                ? group.ToString()
                : $"{group}\n{group.Description}";
        }

        // CTOR: search result
        public FileInfoViewModel(FileInfo source, float score, string? description)
        {
            _source = source;
            this.Name = Path.GetFileName(source.FilePath);
            this.ScoreText = score.ToString("F3");
            this.Description = description;
        }
    }
}

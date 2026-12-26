using Markirator.App.ViewModels.Search;
using Markirator.Core.UseCases.Tools.Tags;
using System;

namespace Markirator.App.Views;

public partial class FileSearchDialog : OverlayDialog
{
    public FileSearchDialog()
    {
        InitializeComponent();
        TagQueryBox.ItemFilter = FilterTagsByLastSegment;
        TagQueryBox.TextSelector = ReplaceLastSegment;
    }

    public FileSearchDialog(FileSearchDialogViewModel viewModel) : this()
    {
        DataContext = viewModel;
    }

    private static bool FilterTagsByLastSegment(string? query, object? item)
    {
        if (item is not string { Length: > 0 } tag || string.IsNullOrEmpty(query))
            return false;

        var segment = query[TagQuerySyntax.GetCompletionStart(query)..].Trim('"');

        return segment.Length > 0 && tag.Contains(segment, StringComparison.OrdinalIgnoreCase);
    }

    private static string ReplaceLastSegment(string? query, string? tag)
    {
        query ??= string.Empty;
        var prefix = query[..TagQuerySyntax.GetCompletionStart(query)];

        return prefix + TagQuerySyntax.QuoteTag(tag ?? string.Empty);
    }
}

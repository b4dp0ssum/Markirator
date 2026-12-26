using System.Globalization;

namespace Markirator.App.ViewModels.Search;

public sealed record FileSearchParameters(
    FileSearchType Type,
    string Query = "",
    float ScoreThreshold = 0.3f,
    string ImagePath = "",
    string Scope = "",
    bool IncludeSubdirectories = true)
{
    public string Summary
    {
        get
        {
            var threshold = ScoreThreshold.ToString("0.00", CultureInfo.InvariantCulture);
            var scope = $"{Scope} ({(IncludeSubdirectories ? "including subdirectories" : "current directory only")})";

            return Type switch
            {
                FileSearchType.Description => $"Description: \"{Query}\" · relevance ≥ {threshold} · {scope}",
                FileSearchType.Tags => $"Tags / attributes: {Query} · {scope}",
                FileSearchType.Face => $"Face: {ImagePath} · relevance ≥ {threshold} · {scope}",
                _ => string.Empty
            };
        }
    }
}

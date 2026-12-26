namespace Markirator.Core.Reports;

public record ReportRecord(ReportLevel Level, string Message)
{
    public string Print() => $"{LevelLabel} {Message}";

    private string LevelLabel => Level switch
    {
        ReportLevel.Info => "ℹ️",
        ReportLevel.Warning => "⚠️",
        _ => "❓"
    };
}
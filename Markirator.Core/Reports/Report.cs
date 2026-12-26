namespace Markirator.Core.Reports;

public record Report(IReadOnlyList<ReportRecord> Records)
{
    public string Print()
    {
        return string.Join(Environment.NewLine, this.Records.Select(x => x.Print()));
    }
}

using Markirator.Core.UseCases.Tools.Targets;

namespace Markirator.Core.UseCases.Complex.FindRestoreMatches;

public record RestoreScope(Guid? GalleryId = null, string? DirectoryPath = null)
{
    public string Label { get; init; } = "All galleries";
    public override string ToString() => Label;
}

public record FindRestoreMatches_Params(Targets Targets, RestoreScope Scope);
public record RestoreCandidate(Guid Id, string FilePath, string GalleryName, int AttributeCount, string Attributes);
public record RestoreMatch(Guid TargetId, string TargetPath, RestoreCandidate[] Candidates);
public record FindRestoreMatches_Result(RestoreMatch[] Matches, int TotalFiles, string[] UnavailableFiles);

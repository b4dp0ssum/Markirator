using Markirator.Core.UseCases.Tools.Targets;

namespace Markirator.Core.UseCases.Complex.ImportFromXnView;

public enum XnViewImportStrategy
{
    AddOnly,
    AddAndUpdate
}

public record ImportFromXnView_Params(
    Targets Targets,
    string? DbFolder = null,
    string? ImagesCatalogPath = null,
    XnViewImportStrategy Strategy = XnViewImportStrategy.AddOnly);

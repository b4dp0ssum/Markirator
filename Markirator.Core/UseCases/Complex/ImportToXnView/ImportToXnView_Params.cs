using Markirator.Core.UseCases.Tools.Targets;

namespace Markirator.Core.UseCases.Complex.ImportToXnView;

public record ImportToXnView_Params(
    Targets Targets,
    string? DbFolder = null,
    string? ImagesCatalogPath = null);

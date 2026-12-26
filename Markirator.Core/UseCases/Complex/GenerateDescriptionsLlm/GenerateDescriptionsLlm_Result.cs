using Markirator.Core.Reports;

namespace Markirator.Core.UseCases.Complex.GenerateDescriptionsLlm;

/// <param name="Described">Number of files described</param>
/// <param name="Skipped">Number of files skipped (unsupported type or existing description)</param>
/// <param name="Failed">Number of files that could not be described</param>
/// <param name="Report">Details of skipped and failed files</param>
public record GenerateDescriptionsLlm_Result(
    int Described,
    int Skipped,
    int Failed,
    Report Report);

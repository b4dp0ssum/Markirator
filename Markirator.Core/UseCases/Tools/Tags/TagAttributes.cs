using Markirator.Core.UseCases.Complex.GenerateDescriptionsLlm;

namespace Markirator.Core.UseCases.Tools.Tags;

/// <summary>
/// Defines which file attributes are considered tags
/// </summary>
internal static class TagAttributes
{
    /// <summary>
    /// Attributes whose values are not tags: an LLM description is continuous text,
    /// not a label, and only adds noise to the tag dictionary
    /// </summary>
    public static readonly string[] NonTagNames = [Constants.LlmDescriptionName];
}

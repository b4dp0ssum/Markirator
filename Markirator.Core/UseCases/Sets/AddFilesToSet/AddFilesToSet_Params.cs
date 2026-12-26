namespace Markirator.Core.UseCases.Sets.AddFilesToSet;

public sealed record AddFilesToSet_Params(Guid GalleryId, Guid SetId, Guid[] FileIds);

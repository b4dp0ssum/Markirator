namespace Markirator.Core.UseCases.Sets.RemoveFilesFromSet;

public sealed record RemoveFilesFromSet_Params(Guid GalleryId, Guid SetId, Guid[] FileIds);

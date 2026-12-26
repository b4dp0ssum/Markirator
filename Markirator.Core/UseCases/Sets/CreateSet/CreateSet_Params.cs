namespace Markirator.Core.UseCases.Sets.CreateSet;

public sealed record CreateSet_Params(Guid GalleryId, Guid? ParentId, string Name);

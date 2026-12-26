namespace Markirator.Core.UseCases.FileAttributes.CreateOrUpdateFileAttribute;

public record CreateOrUpdateFileAttribute_Params(Guid? Id, Guid FileInfoId, string Name, string Value);

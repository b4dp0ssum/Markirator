namespace Markirator.Core.UseCases.FileAttributes.AddFileAttributes;

public record NewFileAttribute(string Name, string Value);

public record AddFileAttributes_Params(Guid[] FileIds, NewFileAttribute[] Attributes);

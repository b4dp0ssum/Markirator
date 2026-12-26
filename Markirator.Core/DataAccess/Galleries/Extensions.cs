namespace Markirator.Core.DataAccess.Galleries;

internal static class Extensions
{
    public static Task<int> Delete(this IGalleriesRepository repo, Guid id)
    {
        return repo.DeleteAll([id]);
    }
}
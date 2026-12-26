namespace Markirator.Core.DataAccess;

/// <summary>
/// Creates the database schema if it does not exist. Must be called once at application startup,
/// before repositories are accessed.
/// </summary>
public interface IDbInitializer
{
    void Initialize();
}

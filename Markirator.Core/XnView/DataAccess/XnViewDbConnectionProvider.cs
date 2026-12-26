using Markirator.Core.XnView.Settings;

namespace Markirator.Core.XnView.DataAccess;

internal sealed class XnViewDbConnectionProvider : IDisposable
{
    private readonly IXnViewSettings _settings;
    private SQLiteConnection? _connection;

    public XnViewDbConnectionProvider(IXnViewSettings settings)
    {
        _settings = settings;
    }

    public SQLiteConnection Connection => _connection ??= new SQLiteConnection(_settings);

    public void Dispose() => _connection?.Dispose();
}

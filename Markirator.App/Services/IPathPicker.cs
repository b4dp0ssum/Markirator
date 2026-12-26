using System.Threading;
using System.Threading.Tasks;

namespace Markirator.App.Services;

public interface IPathPicker
{
    Task<string?> PickFileAsync(string title, string typeName, string[] patterns, CancellationToken cancellationToken = default);
    Task<string?> PickFolderAsync(string title, CancellationToken cancellationToken = default);
}

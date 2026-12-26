using Markirator.Core.Llm.Settings;
using Markirator.Core.VectorStore;
using Markirator.Core.VectorStore.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Markirator.Tests.Unit.VectorStore;

/// <summary>
/// Qdrant server discovery and failures before process startup. Startup itself is not tested here:
/// it requires an external executable of nearly a hundred megabytes.
/// </summary>
[TestFixture]
public class QdrantServerTests
{
    private string _tempDir = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"markirator-qdrant-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Test]
    public async Task GetStatus_ShouldFindExecutableByConfiguredFilePath()
    {
        var exePath = CreateFakeExecutable();
        var server = CreateServer(exePath: exePath);

        var status = await server.GetStatus(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(status.ExecutablePath, Is.EqualTo(exePath));
            Assert.That(status.IsInstalled, Is.True);
        });
    }

    [Test]
    public async Task GetStatus_ShouldFindExecutableWhenConfiguredPathIsFolder()
    {
        // The user may configure the server directory rather than the executable itself
        CreateFakeExecutable();
        var server = CreateServer(exePath: _tempDir);

        var status = await server.GetStatus(CancellationToken.None);

        Assert.That(status.IsInstalled, Is.True);
    }

    [Test]
    public async Task GetStatus_ShouldReportNotInstalledWhenExecutableIsMissing()
    {
        var server = CreateServer(exePath: Path.Combine(_tempDir, "qdrant.exe"));

        var status = await server.GetStatus(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(status.ExecutablePath, Is.Null);
            Assert.That(status.IsInstalled, Is.False);
            Assert.That(status.Address, Is.EqualTo("localhost:6334"));
        });
    }

    [Test]
    public async Task Start_ShouldFailWhenExecutableIsMissing()
    {
        var server = CreateServer(exePath: Path.Combine(_tempDir, "qdrant.exe"));

        var result = await server.Start(CancellationToken.None);

        Assert.That(result.Outcome, Is.EqualTo(QdrantStartOutcome.ExecutableNotFound));
    }

    [Test]
    public async Task Start_ShouldRefuseToStartRemoteServer()
    {
        // This process cannot start Qdrant on a remote machine: report this rather than trying
        var exePath = CreateFakeExecutable();
        var server = CreateServer(exePath: exePath, qdrantUri: "http://qdrant.example.com:6334");

        var result = await server.Start(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Outcome, Is.EqualTo(QdrantStartOutcome.Failed));
            Assert.That(result.Error, Does.Contain("not local"));
        });
    }

    private string CreateFakeExecutable()
    {
        var exePath = Path.Combine(_tempDir, "qdrant.exe");
        File.WriteAllText(exePath, string.Empty);
        return exePath;
    }

    private static IQdrantServer CreateServer(string exePath, string qdrantUri = "http://localhost:6334")
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Llm:QdrantUri"] = qdrantUri,
                ["Llm:QdrantExePath"] = exePath
            })
            .Build();

        return new QdrantServer(new LlmSettings(configuration), NullLogger<QdrantServer>.Instance);
    }
}

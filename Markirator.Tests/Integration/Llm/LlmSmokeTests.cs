using Markirator.Core.DataAccess;
using Markirator.Core.Inference.Faces;
using Markirator.Core.Llm;
using Markirator.Core.Llm.Settings;
using Markirator.Core.Media;
using Markirator.Core.UseCases;
using Markirator.Core.UseCases.Complex.GenerateDescriptionsLlm;
using Markirator.Core.UseCases.Complex.SearchByDescription;
using Markirator.Core.UseCases.Complex.SearchByFace;
using Markirator.Core.UseCases.Tools.MediaDescription;
using Markirator.Core.VectorStore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Markirator.Tests.Integration.Llm;

[TestFixture]
public class LlmSmokeTests
{
    private ServiceProvider _serviceProvider = null!;
    private string _testDir = null!;

    [SetUp]
    public void Setup()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"markirator_llm_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Llm:DescriptionModelName"] = "test-vision-model",
                ["Llm:ImageExtensions"] = ".jpg, .png, .webp",
                ["Llm:VideoExtensions"] = ".mp4",
                ["Llm:MaxImageWidth"] = "256",
                ["Llm:MaxImageHeight"] = "256"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging(x => x.SetMinimumLevel(LogLevel.Warning));
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IConfigurationRoot>(configuration);
        services.AddDataAccessWithDbPath(Path.Combine(_testDir, "test_llm.db"));
        services.AddLlm();
        services.AddUseCases();

        _serviceProvider = services.BuildServiceProvider();
    }

    [TearDown]
    public void TearDown()
    {
        _serviceProvider.Dispose();

        if (Directory.Exists(_testDir))
            Directory.Delete(_testDir, true);
    }

    [Test]
    public void AllLlmServices_AreResolvable()
    {
        using var scope = _serviceProvider.CreateScope();
        var provider = scope.ServiceProvider;

        Assert.Multiple(() =>
        {
            Assert.That(provider.GetRequiredService<ILlmSettings>(), Is.Not.Null);
            Assert.That(provider.GetRequiredService<IMediaDescriptionBuilder>(), Is.Not.Null);
            Assert.That(provider.GetRequiredService<IVideoFrameExtractor>(), Is.Not.Null);
            Assert.That(provider.GetRequiredService<IDescriptionVectorStore>(), Is.Not.Null);
            Assert.That(provider.GetRequiredService<IGenerateDescriptionsLlm_UseCase>(), Is.Not.Null);
            Assert.That(provider.GetRequiredService<ISearchByDescription_UseCase>(), Is.Not.Null);
            Assert.That(provider.GetRequiredService<ISearchByFace_UseCase>(), Is.Not.Null);
        });
    }

    [Test]
    public void LlmSettings_ReadExtensionsAndDefaults()
    {
        using var scope = _serviceProvider.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<ILlmSettings>();

        Assert.Multiple(() =>
        {
            Assert.That(settings.ImageExtensions, Is.EquivalentTo(new[] { ".jpg", ".png", ".webp" }));
            Assert.That(settings.VideoExtensions, Is.EquivalentTo(new[] { ".mp4" }));
            Assert.That(settings.DescriptionModelName, Is.EqualTo("test-vision-model"));
            Assert.That(settings.QdrantUri.Port, Is.EqualTo(6334));
            Assert.That(settings.QdrantTextVectorSize, Is.EqualTo(768));
        });
    }

    [Test]
    public void LlmSettings_DisableRetriesByDefault()
    {
        using var scope = _serviceProvider.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<ILlmSettings>();

        // Retrying long inference forces the server to compute it again
        Assert.That(settings.MaxRetries, Is.Zero);
        Assert.That(settings.DescriptionModelTimeOutSec, Is.EqualTo(300));
    }

    [Test]
    public void MediaDescriptionBuilder_RecognizesSupportedTypes()
    {
        using var scope = _serviceProvider.CreateScope();
        var builder = scope.ServiceProvider.GetRequiredService<IMediaDescriptionBuilder>();

        Assert.Multiple(() =>
        {
            Assert.That(builder.IsSupported(@"C:\a\b.JPG"), Is.True);
            Assert.That(builder.IsSupported(@"C:\a\b.mp4"), Is.True);
            Assert.That(builder.IsSupported(@"C:\a\b.txt"), Is.False);
        });
    }

    [Test]
    public void FaceRecognizer_RunsOnRealImage()
    {
        var imagePath = FindTestImage();
        if (imagePath == null)
            Assert.Ignore("No test image available");

        var recognizer = _serviceProvider.GetRequiredService<IFaceRecognizer>();

        var faces = recognizer.GetFaceEmbeddings(imagePath!);

        // Faces are not guaranteed to be present: verify that the pipeline completes without exceptions
        Assert.That(faces, Is.Not.Null);
        TestContext.WriteLine($"{imagePath}: {faces.Count} face(s)");

        foreach (var face in faces)
            Assert.That(face.Length, Is.GreaterThan(0));
    }

    private static string? FindTestImage()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".testEnv", "gallery1"));

        if (!Directory.Exists(root))
            return null;

        return Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
            .FirstOrDefault(x => x.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                              || x.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
    }
}

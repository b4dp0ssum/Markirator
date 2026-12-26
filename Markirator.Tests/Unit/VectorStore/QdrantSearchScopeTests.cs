using Markirator.Core.Inference.LlmModels;
using Markirator.Core.Llm.Settings;
using Markirator.Core.VectorStore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Markirator.Tests.Unit.VectorStore;

[TestFixture]
public class QdrantSearchScopeTests
{
    [Test]
    public void ExplicitScope_BuildsExactKeywordFilterOnExistingPathPayload()
    {
        // Arrange
        string[] paths = [@"C:\photos\a.jpg", @"C:\photos\sub\b.jpg"];

        // Act
        var filter = QdrantDescriptionVectorStore.BuildSearchFilter(paths);

        // Assert
        Assert.That(filter, Is.Not.Null);
        var field = filter!.Must.Single().Field;
        Assert.That(field.Key, Is.EqualTo("image_path"));
        Assert.That(field.Match.Keywords.Strings, Is.EquivalentTo(paths));
    }

    [Test]
    public void UnscopedCoreCall_PreservesGlobalFilterContract()
    {
        // Arrange
        IReadOnlyList<string>? paths = null;

        // Act
        var filter = QdrantDescriptionVectorStore.BuildSearchFilter(paths);

        // Assert
        Assert.That(filter, Is.Null);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task EmptyScope_DoesNotGenerateEmbeddingsOrContactQdrant(bool byFace)
    {
        // Arrange
        var embeddings = Substitute.For<IEmbeddingGenerator>();
        var clients = Substitute.For<IQdrantClientProvider>();
        var store = new QdrantDescriptionVectorStore(
            Substitute.For<ILlmSettings>(),
            embeddings,
            clients,
            NullLogger<QdrantDescriptionVectorStore>.Instance);

        // Act
        var results = byFace
            ? await store.SearchByFaces([new[] { 1f, 0f }], 0.3f, filePaths: [])
            : await store.SearchByText("cat", 0.3f, filePaths: []);

        // Assert
        Assert.That(results, Is.Empty);
        Assert.That(embeddings.ReceivedCalls(), Is.Empty);
        Assert.That(clients.ReceivedCalls(), Is.Empty);
    }
}

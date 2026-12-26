using Markirator.Core.Inference.LlmModels;

namespace Markirator.Tests.Unit.Inference;

/// <summary>
/// Task prefixes and vector normalization: either can silently break search,
/// so test them explicitly.
/// </summary>
[TestFixture]
public class EmbeddingTextTests
{
    private const string DocumentPrefix = "search_document: ";
    private const string QueryPrefix = "search_query: ";

    [Test]
    public void ApplyPrefix_Document_UsesDocumentPrefix()
    {
        var result = EmbeddingText.ApplyPrefix(
            "кот на диване",
            EmbeddingPurpose.Document,
            DocumentPrefix,
            QueryPrefix);

        Assert.That(result, Is.EqualTo("search_document: кот на диване"));
    }

    [Test]
    public void ApplyPrefix_Query_UsesQueryPrefix()
    {
        var result = EmbeddingText.ApplyPrefix(
            "кот на диване",
            EmbeddingPurpose.Query,
            DocumentPrefix,
            QueryPrefix);

        Assert.That(result, Is.EqualTo("search_query: кот на диване"));
    }

    [Test]
    public void ApplyPrefix_EmptyPrefix_LeavesTextAsIs()
    {
        var result = EmbeddingText.ApplyPrefix(
            "кот на диване",
            EmbeddingPurpose.Query,
            string.Empty,
            string.Empty);

        Assert.That(result, Is.EqualTo("кот на диване"));
    }

    [Test]
    public void Normalize_MakesVectorUnitLength()
    {
        var result = EmbeddingText.Normalize([3f, 4f]);

        Assert.Multiple(() =>
        {
            Assert.That(result[0], Is.EqualTo(0.6f).Within(1e-6f));
            Assert.That(result[1], Is.EqualTo(0.8f).Within(1e-6f));
        });
    }

    [Test]
    public void Normalize_LongAndShortVectorsWithSameDirection_BecomeEqual()
    {
        // This is the point: with Distance.Dot, an unnormalized long vector would
        // outrank a short one solely because of its length, regardless of meaning
        var shortVector = EmbeddingText.Normalize([1f, 2f, 2f]);
        var longVector = EmbeddingText.Normalize([10f, 20f, 20f]);

        Assert.That(longVector, Is.EqualTo(shortVector).Within(1e-6f));
    }

    [Test]
    public void Normalize_ZeroVector_StaysZero()
    {
        var result = EmbeddingText.Normalize([0f, 0f, 0f]);

        Assert.That(result, Is.EqualTo(new[] { 0f, 0f, 0f }));
    }
}

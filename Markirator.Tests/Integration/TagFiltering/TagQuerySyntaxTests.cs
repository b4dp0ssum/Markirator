using Markirator.Core.UseCases.Tools.Tags;

namespace Markirator.Tests.Integration.TagFiltering;

[TestFixture]
public class TagQuerySyntaxTests
{
    [TestCase("cat, do", "do")]
    [TestCase("(cat OR do", "do")]
    [TestCase("cat AND NOT out", "out")]
    [TestCase("\"cat\" OR do", "do")]
    [TestCase("cat AND \"dog OR ca", "\"dog OR ca")]
    [TestCase("\"cat, dog\" AND out", "out")]
    [TestCase("black ca", "black ca")]
    [TestCase("cat OR ", "")]
    [TestCase("NOT @User_Ra", "@User_Ra")]
    [TestCase("@User_Rate = lo", "lo")]
    [TestCase("@\"Name OR value\" = \"cat OR do", "\"cat OR do")]
    public void Completion_ShouldPreserveOperatorsAndQuotedTags(string query, string expected)
    {
        Assert.That(query[TagQuerySyntax.GetCompletionStart(query)..], Is.EqualTo(expected));
    }
}

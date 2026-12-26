using Grpc.Core;
using Markirator.Core.UseCases.Complex.SearchByDescription;
using Markirator.Core.UseCases.Tools.SearchHits;
using Markirator.Core.VectorStore;
using Markirator.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Markirator.Tests.Integration.Llm;

[TestFixture]
public class SearchByDescriptionErrorTests
{
    [TestCase(StatusCode.Unavailable, false)]
    [TestCase(StatusCode.Unavailable, true)]
    [TestCase(StatusCode.DeadlineExceeded, false)]
    [TestCase(StatusCode.DeadlineExceeded, true)]
    public void ConnectionFailure_IsTranslatedToHelpfulWarning(StatusCode status, bool duringSearch)
    {
        var original = new RpcException(new Status(status, "Technical gRPC details"));
        var store = new FakeDescriptionVectorStore
        {
            EnsureCollectionError = duringSearch ? null : original,
            SearchByTextError = duringSearch ? original : null
        };
        var useCase = CreateUseCase(store);

        var error = Assert.ThrowsAsync<QdrantUnavailableException>(() =>
            useCase.Execute(new SearchByDescription_Params("cat", null), CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(error!.InnerException, Is.SameAs(original));
            Assert.That(error.Message, Does.Contain("START QDRANT"));
            Assert.That(error.Message, Does.Not.Contain("Technical gRPC details"));
        });
    }

    [TestCase(StatusCode.PermissionDenied)]
    [TestCase(StatusCode.InvalidArgument)]
    [TestCase(StatusCode.Cancelled)]
    public void OtherGrpcErrors_AreNotReportedAsConnectionFailures(StatusCode status)
    {
        var original = new RpcException(new Status(status, "Other failure"));
        var useCase = CreateUseCase(new FakeDescriptionVectorStore { EnsureCollectionError = original });

        var error = Assert.ThrowsAsync<RpcException>(() =>
            useCase.Execute(new SearchByDescription_Params("cat", null), CancellationToken.None));

        Assert.That(error, Is.SameAs(original));
    }

    [Test]
    public void UserCancellation_IsNotReportedAsConnectionFailure()
    {
        var original = new RpcException(new Status(StatusCode.Unavailable, "Unavailable"));
        var useCase = CreateUseCase(new FakeDescriptionVectorStore { EnsureCollectionError = original });

        var error = Assert.ThrowsAsync<RpcException>(() =>
            useCase.Execute(new SearchByDescription_Params("cat", null), new CancellationToken(true)));

        Assert.That(error, Is.SameAs(original));
    }

    private static SearchByDescription_UseCase CreateUseCase(FakeDescriptionVectorStore store)
    {
        var scope = Substitute.For<ISearchScopeResolver>();
        scope.ResolveFilePaths(Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>(), Arg.Any<bool>())
            .Returns((string[]?)null);

        return new SearchByDescription_UseCase(store, null!, scope, NullLogger<SearchByDescription_UseCase>.Instance);
    }
}

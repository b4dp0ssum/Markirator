using Markirator.App.ViewModels.Tagging;
using Markirator.Core;
using Markirator.Core.Reports;
using Markirator.Core.UseCases.Complex.ImportFromXnView;
using Markirator.Core.UseCases.Tools.Targets;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public class ImportFromXnViewDialogViewModelTests
{
    [Test]
    public async Task Start_PassesPathsTargetsAndSelectedStrategyAndClosesWithReport()
    {
        // Arrange
        using var configuration = CreateConfiguration();
        var service = Substitute.For<IMarkiratorService>();
        var targets = new Targets([Guid.NewGuid()], null, null);
        var result = new ImportFromXnView_Result(new Report([]));
        service.ImportFromXnView(Arg.Any<ImportFromXnView_Params>(), Arg.Any<CancellationToken>())
            .Returns(result);
        var vm = new ImportFromXnViewDialogViewModel(service, configuration, targets, "Gallery")
        {
            Strategy = XnViewImportStrategy.AddAndUpdate
        };
        var closed = false;
        vm.RequestClose += (_, _) => closed = true;

        // Act
        await vm.StartCommand.ExecuteAsync(null);

        // Assert
        await service.Received(1).ImportFromXnView(
            Arg.Is<ImportFromXnView_Params>(x =>
                x.Targets == targets &&
                x.DbFolder == @"C:\XnView" &&
                x.ImagesCatalogPath == @"D:\Photos" &&
                x.Strategy == XnViewImportStrategy.AddAndUpdate),
            Arg.Any<CancellationToken>());
        Assert.That(vm.Result, Is.SameAs(result));
        Assert.That(closed, Is.True);
        Assert.That(vm.IsRunning, Is.False);
        Assert.That(vm.CanClose, Is.True);
    }

    [Test]
    public async Task Stop_CancelsOperationAndRestoresInputsWithoutClosingOrReportingError()
    {
        // Arrange
        using var configuration = CreateConfiguration();
        var service = Substitute.For<IMarkiratorService>();
        var pending = new TaskCompletionSource<ImportFromXnView_Result>();
        var token = CancellationToken.None;
        service.ImportFromXnView(Arg.Any<ImportFromXnView_Params>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                token = call.Arg<CancellationToken>();
                token.Register(() => pending.TrySetCanceled(token));
                return pending.Task;
            });
        var vm = new ImportFromXnViewDialogViewModel(service, configuration, new Targets(null, null, null), "Files");
        var closed = false;
        Exception? error = null;
        vm.RequestClose += (_, _) => closed = true;
        vm.ShowError = ex =>
        {
            error = ex;
            return Task.CompletedTask;
        };

        // Act
        var running = vm.StartCommand.ExecuteAsync(null);

        // Assert
        Assert.That(vm.IsRunning, Is.True);
        Assert.That(vm.CanClose, Is.False);
        Assert.That(vm.CloseCommand.CanExecute(null), Is.False);
        Assert.That(vm.CancelCommand.CanExecute(null), Is.True);
        Assert.That(vm.StartCommand.CanExecute(null), Is.False);

        // Act
        vm.CancelCommand.Execute(null);
        await running;

        // Assert
        Assert.That(token.IsCancellationRequested, Is.True);
        Assert.That(vm.Result, Is.Null);
        Assert.That(error, Is.Null);
        Assert.That(closed, Is.False);
        Assert.That(vm.CanClose, Is.True);
        Assert.That(vm.StartCommand.CanExecute(null), Is.True);
    }

    [Test]
    public async Task Failure_ShowsErrorAndAllowsRetry()
    {
        // Arrange
        using var configuration = CreateConfiguration();
        var service = Substitute.For<IMarkiratorService>();
        var failure = new IOException("Database unavailable.");
        service.ImportFromXnView(Arg.Any<ImportFromXnView_Params>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ImportFromXnView_Result>(failure));
        var vm = new ImportFromXnViewDialogViewModel(service, configuration, new Targets(null, null, null), "Files");
        Exception? shown = null;
        vm.ShowError = ex =>
        {
            shown = ex;
            return Task.CompletedTask;
        };

        // Act
        await vm.StartCommand.ExecuteAsync(null);

        // Assert
        Assert.That(shown, Is.SameAs(failure));
        Assert.That(vm.Result, Is.Null);
        Assert.That(vm.IsRunning, Is.False);
        Assert.That(vm.CanClose, Is.True);
        Assert.That(vm.StartCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void NewDialog_DefaultsToAddOnlyAndExplainsStrategyChanges()
    {
        // Arrange
        using var configuration = CreateConfiguration();
        var vm = new ImportFromXnViewDialogViewModel(
            Substitute.For<IMarkiratorService>(), configuration, new Targets(null, null, null), "Files");
        var changed = new List<string?>();
        vm.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        // Assert
        Assert.That(vm.Strategy, Is.EqualTo(XnViewImportStrategy.AddOnly));
        Assert.That(vm.StrategyDescription, Does.Contain("preserve"));

        // Act
        vm.Strategy = XnViewImportStrategy.AddAndUpdate;

        // Assert
        Assert.That(changed, Does.Contain(nameof(vm.StrategyDescription)));
        Assert.That(vm.StrategyDescription, Does.Contain("removed categories"));
    }

    private static ConfigurationRoot CreateConfiguration()
    {
        return (ConfigurationRoot)new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["XnViewSettings:DbFolder"] = @"C:\XnView",
                ["XnViewSettings:ImagesCatalogPath"] = @"D:\Photos"
            })
            .Build();
    }
}

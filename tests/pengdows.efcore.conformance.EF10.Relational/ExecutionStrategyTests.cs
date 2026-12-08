using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class ExecutionStrategyTests
{
    [Fact]
    [BehavioralCoverage("EF10-FEAT-EXECUTION-STRATEGY-ASYNC", "Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade.CreateExecutionStrategy", "Microsoft.EntityFrameworkCore.Storage.ExecutionStrategyExtensions.ExecuteInTransactionAsync", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync")]
    public async Task ExecuteInTransactionAsync_CommitsWorkThatTheStrategyRuns()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var id = Guid.NewGuid();
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
        var strategy = context.Database.CreateExecutionStrategy();

        await strategy.ExecuteInTransactionAsync(
            async ct =>
            {
                context.StrategyRows.Add(new StrategyRow { Id = id, Label = "committed" });
                await context.SaveChangesAsync(ct);
            },
            ct => Task.FromResult(false),
            TestContext.Current.CancellationToken);

        await using var reader = ProviderTestRuntime.CreateContext();
        Assert.Equal("committed", (await reader.StrategyRows.SingleAsync(r => r.Id == id, TestContext.Current.CancellationToken)).Label);
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-EXECUTION-STRATEGY-ROLLBACK-ASYNC", "Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade.CreateExecutionStrategy", "Microsoft.EntityFrameworkCore.Storage.ExecutionStrategyExtensions.ExecuteInTransactionAsync")]
    public async Task ExecuteInTransactionAsync_RollsBackWorkWhenTheOperationThrows()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var id = Guid.NewGuid();
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
        var strategy = context.Database.CreateExecutionStrategy();

        await Assert.ThrowsAsync<InvalidOperationException>(() => strategy.ExecuteInTransactionAsync(
            async ct =>
            {
                context.StrategyRows.Add(new StrategyRow { Id = id, Label = "rolled back" });
                await context.SaveChangesAsync(ct);
                throw new InvalidOperationException("stop after write");
            },
            ct => Task.FromResult(false),
            TestContext.Current.CancellationToken));

        await using var reader = ProviderTestRuntime.CreateContext();
        Assert.False(await reader.StrategyRows.AnyAsync(r => r.Id == id, TestContext.Current.CancellationToken));
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-EXECUTION-STRATEGY-SYNC", "Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade.CreateExecutionStrategy", "Microsoft.EntityFrameworkCore.Storage.ExecutionStrategyExtensions.Execute", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges")]
    public async Task Execute_ReturnsTheOperationResultAndPersistsItsWork()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var id = Guid.NewGuid();
        using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
        var strategy = context.Database.CreateExecutionStrategy();

        var written = strategy.Execute(() =>
        {
            context.StrategyRows.Add(new StrategyRow { Id = id, Label = "sync" });
            context.SaveChanges();
            return context.StrategyRows.Count(r => r.Id == id);
        });

        Assert.Equal(1, written);
        using var reader = ProviderTestRuntime.CreateContext();
        Assert.Equal("sync", reader.StrategyRows.Single(r => r.Id == id).Label);
    }

}

internal sealed class StrategyRow
{
    public Guid Id { get; set; }

    public string Label { get; set; } = "";
}

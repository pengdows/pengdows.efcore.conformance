using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class SplitQueryTests
{
    [Fact]
    [BehavioralCoverage("EF10-FEAT-SPLIT-QUERY-ASYNC", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsSplitQuery", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsSingleQuery", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.Include")]
    public async Task SplitAndSingleQueries_ReturnTheSameGraphAsync()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var orderId = Guid.NewGuid();
        var name = $"Order {orderId:N}";
        await using (var writer = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(writer, TestContext.Current.CancellationToken);
            writer.SplitOrders.Add(new SplitOrder
            {
                Id = orderId,
                Name = name,
                Lines = { new SplitLine { Id = Guid.NewGuid(), OrderId = orderId, Sku = "A-1" }, new SplitLine { Id = Guid.NewGuid(), OrderId = orderId, Sku = "B-2" } },
                Notes = { new SplitNote { Id = Guid.NewGuid(), OrderId = orderId, Text = "fragile" } }
            });
            await writer.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reader = ProviderTestRuntime.CreateContext();
        var split = await reader.SplitOrders.AsSplitQuery()
            .Include(order => order.Lines)
            .Include(order => order.Notes)
            .SingleAsync(order => order.Id == orderId, TestContext.Current.CancellationToken);
        var single = await reader.SplitOrders.AsSingleQuery()
            .Include(order => order.Lines)
            .Include(order => order.Notes)
            .SingleAsync(order => order.Id == orderId, TestContext.Current.CancellationToken);

        Assert.Equal(Snapshot(single), Snapshot(split));
        Assert.Equal(2, split.Lines.Count);
        Assert.Single(split.Notes);
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-SPLIT-QUERY-SYNC", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsSplitQuery", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsSingleQuery", "System.Linq.Queryable.Single")]
    public async Task SplitQuery_LoadsEveryCollectionSynchronously()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var orderId = Guid.NewGuid();
        await using (var writer = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(writer, TestContext.Current.CancellationToken);
            writer.SplitOrders.Add(new SplitOrder
            {
                Id = orderId,
                Name = $"Sync {orderId:N}",
                Lines = { new SplitLine { Id = Guid.NewGuid(), OrderId = orderId, Sku = "C-3" } },
                Notes = { new SplitNote { Id = Guid.NewGuid(), OrderId = orderId, Text = "first" }, new SplitNote { Id = Guid.NewGuid(), OrderId = orderId, Text = "second" } }
            });
            await writer.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var reader = ProviderTestRuntime.CreateContext();
        var order = reader.SplitOrders.AsSplitQuery()
            .Include(o => o.Lines)
            .Include(o => o.Notes)
            .Single(o => o.Id == orderId);

        Assert.Equal("C-3", Assert.Single(order.Lines).Sku);
        Assert.Equal(new[] { "first", "second" }, order.Notes.Select(n => n.Text).Order());
    }

    private static string Snapshot(SplitOrder order) =>
        string.Join("|", order.Name,
            string.Join(",", order.Lines.Select(l => l.Sku).Order()),
            string.Join(",", order.Notes.Select(n => n.Text).Order()));
}

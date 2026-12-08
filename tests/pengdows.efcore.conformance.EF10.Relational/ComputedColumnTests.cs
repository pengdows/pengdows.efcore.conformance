using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class ComputedColumnTests
{
    [Fact]
    [BehavioralCoverage("EF10-FEAT-COMPUTED-COLUMN-ASYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder.HasComputedColumnSql", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task DatabaseComputesValue_ReadableAfterInsertAndUpdateAsync()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var id = Guid.NewGuid();
        await using (var context = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
            context.ComputedMeasurements.Add(new ComputedMeasurement { Id = id, Width = 3, Height = 4 });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var reader = ProviderTestRuntime.CreateContext())
        {
            var row = await reader.ComputedMeasurements.SingleAsync(m => m.Id == id, TestContext.Current.CancellationToken);
            Assert.Equal(12, row.Area);
        }

        await using (var writer = ProviderTestRuntime.CreateContext())
        {
            var row = await writer.ComputedMeasurements.SingleAsync(m => m.Id == id, TestContext.Current.CancellationToken);
            row.Width = 5;
            await writer.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var verifier = ProviderTestRuntime.CreateContext();
        var updated = await verifier.ComputedMeasurements.SingleAsync(m => m.Id == id, TestContext.Current.CancellationToken);
        Assert.Equal(20, updated.Area);
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-COMPUTED-COLUMN-SYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder.HasComputedColumnSql", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges", "System.Linq.Queryable.Single")]
    public async Task DatabaseComputesValue_ReadableAfterInsertSynchronously()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var id = Guid.NewGuid();
        using (var context = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
            context.ComputedMeasurements.Add(new ComputedMeasurement { Id = id, Width = 6, Height = 7 });
            context.SaveChanges();
        }

        using var reader = ProviderTestRuntime.CreateContext();
        Assert.Equal(42, reader.ComputedMeasurements.Single(m => m.Id == id).Area);
    }

}

internal sealed class ComputedMeasurement
{
    public Guid Id { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public int Area { get; set; }
}

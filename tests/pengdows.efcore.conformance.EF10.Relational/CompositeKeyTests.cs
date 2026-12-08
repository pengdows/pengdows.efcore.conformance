using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class CompositeKeyTests
{
    [Fact]
    [BehavioralCoverage("EF10-FEAT-COMPOSITE-KEY-ASYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder.HasKey", "Microsoft.EntityFrameworkCore.DbContext.FindAsync", "Microsoft.EntityFrameworkCore.Metadata.Builders.ReferenceReferenceBuilder.HasForeignKey")]
    public async Task CompositeKeyAndForeignKey_FindAndNavigateAsync()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var code = Guid.NewGuid().ToString("N")[..8];
        var storeId = Guid.NewGuid();
        await using (var writer = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(writer, TestContext.Current.CancellationToken);
            writer.CompositeRegions.Add(new CompositeRegion { Country = "NZ", Code = code, Name = "North" });
            writer.CompositeStores.Add(new CompositeStore { Id = storeId, Country = "NZ", RegionCode = code, Name = "Shop" });
            await writer.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reader = ProviderTestRuntime.CreateContext();
        var region = await reader.CompositeRegions.FindAsync(new object[] { "NZ", code }, TestContext.Current.CancellationToken);
        Assert.NotNull(region);
        Assert.Equal("North", region.Name);

        var store = await reader.CompositeStores.Include(s => s.Region)
            .SingleAsync(s => s.Id == storeId, TestContext.Current.CancellationToken);
        Assert.Equal("North", store.Region!.Name);
        Assert.Null(await reader.CompositeRegions.FindAsync(new object[] { "AU", code }, TestContext.Current.CancellationToken));
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-COMPOSITE-KEY-FK-REJECTS-SYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder.HasKey", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges", "Microsoft.EntityFrameworkCore.Metadata.Builders.ReferenceReferenceBuilder.HasForeignKey")]
    public async Task CompositeForeignKey_RejectsAPairWithNoMatchingPrincipal()
    {
        ProviderTestRuntime.RequireCapability("relational");
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
        // The country matches an existing region but the code does not: the composite key must be matched as a whole.
        context.CompositeStores.Add(new CompositeStore { Id = Guid.NewGuid(), Country = "NZ", RegionCode = $"missing-{Guid.NewGuid():N}"[..12], Name = "Orphan" });

        Assert.Throws<DbUpdateException>(() => context.SaveChanges());
    }
}

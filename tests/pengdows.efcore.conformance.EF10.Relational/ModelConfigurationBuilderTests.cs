using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class ModelConfigurationBuilderTests
{
    [Fact]
    [BehavioralCoverage("EF10-FEAT-CONVENTION-PROPERTIES-ASYNC", "Microsoft.EntityFrameworkCore.DbContext.ConfigureConventions", "Microsoft.EntityFrameworkCore.Metadata.Builders.ModelConfigurationBuilder.Properties", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task ConventionAppliesToEveryPropertyOfTheConfiguredType_RoundTripsAsync()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var id = Guid.NewGuid();
        var code = new ConventionCode($"CONV-{id:N}"[..16]);
        await using (var context = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
            context.ConventionRecords.Add(new ConventionRecord { Id = id, Code = code });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reader = ProviderTestRuntime.CreateContext();
        var stored = await reader.ConventionRecords.SingleAsync(r => r.Id == id, TestContext.Current.CancellationToken);
        Assert.Equal(code, stored.Code);
        var raw = await reader.Database.SqlQuery<string>(
            $"SELECT code AS Value FROM ef10feat_conventions WHERE id = {id}").SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(code.Value, raw);
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-CONVENTION-PROPERTIES-SYNC", "Microsoft.EntityFrameworkCore.DbContext.ConfigureConventions", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges", "System.Linq.Queryable.Single")]
    public async Task ConventionAppliesToEveryPropertyOfTheConfiguredType_RoundTripsSynchronously()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var id = Guid.NewGuid();
        var code = new ConventionCode($"SYNC-{id:N}"[..16]);
        using (var context = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
            context.ConventionRecords.Add(new ConventionRecord { Id = id, Code = code });
            context.SaveChanges();
        }

        using var reader = ProviderTestRuntime.CreateContext();
        Assert.Equal(code, reader.ConventionRecords.Single(r => r.Id == id).Code);
    }
}

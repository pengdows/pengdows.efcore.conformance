using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class SqlQueryMappingTests
{
    [Fact]
    [BehavioralCoverage("EF10-FEAT-TO-SQL-QUERY-ASYNC", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions.ToSqlQuery", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task KeylessEntityMappedToSqlQuery_ComposesWithLinqAsync()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var prefix = $"sqlq-async-{Guid.NewGuid():N}";
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
        context.ViewPeople.AddRange(
            new ViewPerson { Id = Guid.NewGuid(), Name = $"{prefix}-kept", Active = true },
            new ViewPerson { Id = Guid.NewGuid(), Name = $"{prefix}-dropped", Active = false });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var rows = await context.SqlQueryPeople
            .Where(row => row.Name.StartsWith(prefix))
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal([$"{prefix}-kept"], rows.Select(row => row.Name));
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-TO-SQL-QUERY-SYNC", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions.ToSqlQuery", "System.Linq.Queryable.ToList")]
    public async Task KeylessEntityMappedToSqlQuery_ComposesWithLinqSynchronously()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var prefix = $"sqlq-sync-{Guid.NewGuid():N}";
        using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
        context.ViewPeople.Add(new ViewPerson { Id = Guid.NewGuid(), Name = $"{prefix}-kept", Active = true });
        context.SaveChanges();

        var rows = context.SqlQueryPeople.Where(row => row.Name.StartsWith(prefix)).ToList();

        Assert.Equal([$"{prefix}-kept"], rows.Select(row => row.Name));
    }
}

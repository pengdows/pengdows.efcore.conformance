#pragma warning disable EF1002 // the view name is a fixed test identifier, never user input
using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class ViewMappingTests
{
    [Fact]
    [BehavioralCoverage("EF10-FEAT-VIEW-MAPPING-ASYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder.ToView", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task KeylessEntityMappedToView_ReturnsOnlyRowsTheViewSelectsAsync()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var prefix = $"view-async-{Guid.NewGuid():N}";
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
        await CreateActiveView(context);
        context.ViewPeople.AddRange(
            new ViewPerson { Id = Guid.NewGuid(), Name = $"{prefix}-b", Active = true },
            new ViewPerson { Id = Guid.NewGuid(), Name = $"{prefix}-inactive", Active = false },
            new ViewPerson { Id = Guid.NewGuid(), Name = $"{prefix}-a", Active = true });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var rows = await context.ActivePeople
            .Where(row => row.Name.StartsWith(prefix))
            .OrderBy(row => row.Name)
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal([$"{prefix}-a", $"{prefix}-b"], rows.Select(row => row.Name));
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-VIEW-MAPPING-SYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder.ToView", "System.Linq.Queryable.ToList")]
    public async Task KeylessEntityMappedToView_ReturnsOnlyRowsTheViewSelectsSynchronously()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var prefix = $"view-sync-{Guid.NewGuid():N}";
        using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
        await CreateActiveView(context);
        context.ViewPeople.Add(new ViewPerson { Id = Guid.NewGuid(), Name = $"{prefix}-active", Active = true });
        context.ViewPeople.Add(new ViewPerson { Id = Guid.NewGuid(), Name = $"{prefix}-inactive", Active = false });
        context.SaveChanges();

        var rows = context.ActivePeople.Where(row => row.Name.StartsWith(prefix)).ToList();

        Assert.Equal([$"{prefix}-active"], rows.Select(row => row.Name));
    }

    private static async Task CreateActiveView(ConformanceDbContext context)
    {
        await context.Database.ExecuteSqlRawAsync(
            $"DROP VIEW IF EXISTS {FeatureSchema.ActivePeopleView}",
            TestContext.Current.CancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            $"CREATE VIEW {FeatureSchema.ActivePeopleView} AS SELECT name FROM ef10feat_view_people WHERE active = 1",
            TestContext.Current.CancellationToken);
    }
}

internal sealed class ViewPerson
{
    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public bool Active { get; set; }
}

internal sealed class ActivePersonRow
{
    public string Name { get; set; } = "";
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
public sealed class ShadowPropertyTests
{
    [Fact]
    [BehavioralCoverage(
        "EF10-QUERY-SHADOW-PROPERTY-SYNC",
        "Microsoft.EntityFrameworkCore.Metadata.IReadOnlyPropertyBase.IsShadowProperty",
        "Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry.Property",
        "Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry.CurrentValue",
        "Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry.IsModified",
        "Microsoft.EntityFrameworkCore.ChangeTracking.ChangeTracker.Clear",
        "Microsoft.EntityFrameworkCore.DbSet`1.Add",
        "Microsoft.EntityFrameworkCore.DbContext.SaveChanges",
        "System.Data.Common.DbCommand.ExecuteScalar")]
    public async Task ShadowProperty_CanBeSetUpdatedAndReloadedSynchronously()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var name = $"shadow-{suffix}";
        var initial = $"initial-{suffix}";
        var expected = $"updated-{suffix}";
        var id = Guid.NewGuid();

        await using (var write = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(write, TestContext.Current.CancellationToken);
            var metadata = write.Model.FindEntityType(typeof(Person))!.FindProperty("ShadowLabel")!;
            Assert.True(metadata.IsShadowProperty());

            var person = new Person { Id = id, Name = name, Age = 39 };
            write.People.Add(person);
            var label = write.Entry(person).Property<string>("ShadowLabel");
            label.CurrentValue = initial;
            Assert.Equal(EntityState.Added, label.EntityEntry.State);
            Assert.Equal(1, write.SaveChanges());

            label.CurrentValue = expected;
            Assert.True(label.IsModified);
            Assert.Equal(1, write.SaveChanges());
            write.ChangeTracker.Clear();

            var reloaded = write.People.Single(candidate => candidate.Id == id);
            Assert.Equal(expected, write.Entry(reloaded).Property<string>("ShadowLabel").CurrentValue);
        }

        await using var connection = ProviderTestRuntime.CreateConnection();
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT shadowlabel FROM ef10conformancepeople WHERE name = '{name}'";
        Assert.Equal(expected, command.ExecuteScalar());
    }

    [Fact]
    [BehavioralCoverage(
        "EF10-QUERY-SHADOW-PROPERTY-ASYNC",
        "Microsoft.EntityFrameworkCore.Metadata.IReadOnlyPropertyBase.IsShadowProperty",
        "Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry.Property",
        "Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry.CurrentValue",
        "Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry.IsModified",
        "Microsoft.EntityFrameworkCore.ChangeTracking.ChangeTracker.Clear",
        "Microsoft.EntityFrameworkCore.DbSet`1.Add",
        "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync",
        "System.Data.Common.DbCommand.ExecuteScalarAsync")]
    public async Task ShadowProperty_CanBeSetUpdatedAndReloadedAsynchronously()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var name = $"shadow-{suffix}";
        var initial = $"initial-{suffix}";
        var expected = $"updated-{suffix}";
        var id = Guid.NewGuid();
        var cancellationToken = TestContext.Current.CancellationToken;

        await using (var write = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(write, cancellationToken);
            var metadata = write.Model.FindEntityType(typeof(Person))!.FindProperty("ShadowLabel")!;
            Assert.True(metadata.IsShadowProperty());

            var person = new Person { Id = id, Name = name, Age = 39 };
            write.People.Add(person);
            var label = write.Entry(person).Property<string>("ShadowLabel");
            label.CurrentValue = initial;
            Assert.Equal(EntityState.Added, label.EntityEntry.State);
            Assert.Equal(1, await write.SaveChangesAsync(cancellationToken));

            label.CurrentValue = expected;
            Assert.True(label.IsModified);
            Assert.Equal(1, await write.SaveChangesAsync(cancellationToken));
            write.ChangeTracker.Clear();

            var reloaded = await write.People.SingleAsync(candidate => candidate.Id == id, cancellationToken);
            Assert.Equal(expected, write.Entry(reloaded).Property<string>("ShadowLabel").CurrentValue);
        }

        await using var connection = ProviderTestRuntime.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT shadowlabel FROM ef10conformancepeople WHERE name = '{name}'";
        Assert.Equal(expected, await command.ExecuteScalarAsync(cancellationToken));
    }

    [Fact]
    [BehavioralCoverage(
        "EF10-QUERY-SHADOW-PROPERTY-FILTER-SYNC",
        "Microsoft.EntityFrameworkCore.EF.Property",
        "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.IgnoreQueryFilters",
        "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsNoTracking",
        "System.Linq.Queryable.Where",
        "System.Linq.Queryable.ToList")]
    public async Task ShadowPropertyPredicate_ComposesWithNamedFiltersSynchronously()
    {
        var prefix = $"shadow-filter-{Guid.NewGuid():N}";
        await SeedFilterRowsAsync(prefix);

        await using var context = ProviderTestRuntime.CreateContext();
        var visible = context.People
            .Where(person => person.Name.StartsWith(prefix) && EF.Property<string>(person, "ShadowLabel") == "match")
            .Select(person => person.Name)
            .ToList();
        var includeDeleted = context.People.IgnoreQueryFilters(["SoftDelete"])
            .AsNoTracking()
            .Where(person => person.Name.StartsWith(prefix) && EF.Property<string>(person, "ShadowLabel") == "match")
            .Select(person => person.Name)
            .OrderBy(name => name)
            .ToList();

        Assert.Equal(new[] { $"{prefix}-active" }, visible);
        Assert.Equal(new[] { $"{prefix}-active", $"{prefix}-deleted" }, includeDeleted);
    }

    [Fact]
    [BehavioralCoverage(
        "EF10-QUERY-SHADOW-PROPERTY-FILTER-ASYNC",
        "Microsoft.EntityFrameworkCore.EF.Property",
        "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.IgnoreQueryFilters",
        "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsNoTracking",
        "System.Linq.Queryable.Where",
        "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task ShadowPropertyPredicate_ComposesWithNamedFiltersAsynchronously()
    {
        var prefix = $"shadow-filter-{Guid.NewGuid():N}";
        await SeedFilterRowsAsync(prefix);
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var context = ProviderTestRuntime.CreateContext();
        var visible = await context.People
            .Where(person => person.Name.StartsWith(prefix) && EF.Property<string>(person, "ShadowLabel") == "match")
            .Select(person => person.Name)
            .ToListAsync(cancellationToken);
        var includeDeleted = await context.People.IgnoreQueryFilters(["SoftDelete"])
            .AsNoTracking()
            .Where(person => person.Name.StartsWith(prefix) && EF.Property<string>(person, "ShadowLabel") == "match")
            .Select(person => person.Name)
            .OrderBy(name => name)
            .ToListAsync(cancellationToken);

        Assert.Equal(new[] { $"{prefix}-active" }, visible);
        Assert.Equal(new[] { $"{prefix}-active", $"{prefix}-deleted" }, includeDeleted);
    }

    private static async Task SeedFilterRowsAsync(string prefix)
    {
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.InitializeAsync(context, TestContext.Current.CancellationToken);
        var active = new Person { Id = Guid.NewGuid(), Name = $"{prefix}-active", Age = 35 };
        var deleted = new Person { Id = Guid.NewGuid(), Name = $"{prefix}-deleted", Age = 35, IsDeleted = true };
        var mismatch = new Person { Id = Guid.NewGuid(), Name = $"{prefix}-mismatch", Age = 35 };
        context.People.AddRange(active, deleted, mismatch);
        context.Entry(active).Property<string>("ShadowLabel").CurrentValue = "match";
        context.Entry(deleted).Property<string>("ShadowLabel").CurrentValue = "match";
        context.Entry(mismatch).Property<string>("ShadowLabel").CurrentValue = "other";
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}

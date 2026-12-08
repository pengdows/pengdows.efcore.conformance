using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
public sealed class GeneratedValuesTests
{
    [Fact]
    [BehavioralCoverage("EF10-GENERATED-KEYS-ASYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder.ValueGeneratedOnAdd", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync")]
    public async Task StoreGeneratedIntegerKeys_AreAssignedAndPersistedAsynchronously()
    {
        var records = new[]
        {
            new GeneratedKeyRecord { Name = $"generated async one {Guid.NewGuid():N}" },
            new GeneratedKeyRecord { Name = $"generated async two {Guid.NewGuid():N}" }
        };

        await using (var write = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(write, TestContext.Current.CancellationToken);
            write.GeneratedKeyRecords.AddRange(records);
            Assert.Equal(2, await write.SaveChangesAsync(TestContext.Current.CancellationToken));
            Assert.All(records, record => Assert.True(record.Id > 0));
            Assert.NotEqual(records[0].Id, records[1].Id);
        }

        await using var verify = ProviderTestRuntime.CreateContext();
        var stored = await verify.GeneratedKeyRecords.AsNoTracking()
            .Where(record => records.Select(item => item.Id).Contains(record.Id))
            .OrderBy(record => record.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(records.Select(record => record.Name).Order(), stored.Select(record => record.Name).Order());
    }

    [Fact]
    [BehavioralCoverage("EF10-GENERATED-KEYS-SYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder.ValueGeneratedOnAdd", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges")]
    public async Task StoreGeneratedIntegerKeys_AreAssignedAndPersistedSynchronously()
    {
        var records = new[]
        {
            new GeneratedKeyRecord { Name = $"generated sync one {Guid.NewGuid():N}" },
            new GeneratedKeyRecord { Name = $"generated sync two {Guid.NewGuid():N}" }
        };

        await using (var write = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(write, TestContext.Current.CancellationToken);
            write.GeneratedKeyRecords.AddRange(records);
            Assert.Equal(2, write.SaveChanges());
            Assert.All(records, record => Assert.True(record.Id > 0));
            Assert.NotEqual(records[0].Id, records[1].Id);
        }

        await using var verify = ProviderTestRuntime.CreateContext();
        var stored = verify.GeneratedKeyRecords.AsNoTracking()
            .Where(record => records.Select(item => item.Id).Contains(record.Id))
            .OrderBy(record => record.Id)
            .ToList();
        Assert.Equal(records.Select(record => record.Name).Order(), stored.Select(record => record.Name).Order());
    }

    [Fact]
    [BehavioralCoverage("EF10-GENERATED-DEFAULT-VALUES-ASYNC", "Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions.HasDefaultValue", "Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasDefaultValue(Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder propertyBuilder, System.Object value)", "Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasDefaultValue(Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder propertyBuilder)", "Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasDefaultValue<TProperty>(Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> propertyBuilder)", "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder`1.HasSentinel", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task DatabaseDefaultValues_AreReturnedAfterAsynchronousInsert()
    {
        var expected = new DefaultValueRecord { Id = Guid.NewGuid() };
        await using (var write = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(write, TestContext.Current.CancellationToken);
            write.DefaultValueRecords.Add(expected);
            Assert.Equal(1, await write.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        await using var verify = ProviderTestRuntime.CreateContext();
        var actual = await verify.DefaultValueRecords.AsNoTracking().SingleAsync(
            record => record.Id == expected.Id,
            TestContext.Current.CancellationToken);
        Assert.Equal(3, actual.RetryCount);
        Assert.True(actual.Enabled);
        Assert.Equal("database default", actual.Label);
    }

    [Fact]
    [BehavioralCoverage("EF10-GENERATED-DEFAULT-VALUES-SYNC", "Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions.HasDefaultValue", "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder`1.HasSentinel", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges", "System.Linq.Queryable.Single")]
    public async Task DatabaseDefaultValues_AreReturnedAfterSynchronousInsert()
    {
        var expected = new DefaultValueRecord { Id = Guid.NewGuid() };
        await using (var write = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(write, TestContext.Current.CancellationToken);
            write.DefaultValueRecords.Add(expected);
            Assert.Equal(1, write.SaveChanges());
        }

        await using var verify = ProviderTestRuntime.CreateContext();
        var actual = verify.DefaultValueRecords.AsNoTracking().Single(record => record.Id == expected.Id);
        Assert.Equal(3, actual.RetryCount);
        Assert.True(actual.Enabled);
        Assert.Equal("database default", actual.Label);
    }
}

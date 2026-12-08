using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class TemporalTypeTests
{
    [Fact]
    [BehavioralCoverage("EF10-FEAT-DATE-TIME-TYPES-ASYNC", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task DateOnlyTimeOnlyAndDateTimeOffset_RoundTripAndFilterAsync()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var id = Guid.NewGuid();
        var day = new DateOnly(2026, 11, 26);
        var at = new TimeOnly(13, 45, 30);
        var stamp = new DateTimeOffset(2026, 11, 26, 13, 45, 30, TimeSpan.Zero);
        await using (var writer = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(writer, TestContext.Current.CancellationToken);
            writer.TemporalProbes.Add(new TemporalProbe { Id = id, Day = day, At = at, Stamp = stamp });
            await writer.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reader = ProviderTestRuntime.CreateContext();
        var stored = await reader.TemporalProbes
            .SingleAsync(probe => probe.Id == id && probe.Day == day, TestContext.Current.CancellationToken);

        Assert.Equal(day, stored.Day);
        Assert.Equal(at, stored.At);
        Assert.Equal(stamp, stored.Stamp);
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-DATE-TIME-TYPES-SYNC", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges", "System.Linq.Queryable.Single")]
    public async Task DateOnlyTimeOnlyAndDateTimeOffset_RoundTripSynchronously()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var id = Guid.NewGuid();
        var day = new DateOnly(2001, 2, 3);
        var at = new TimeOnly(23, 59, 1);
        var stamp = new DateTimeOffset(2001, 2, 3, 4, 5, 6, TimeSpan.Zero);
        using (var writer = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(writer, TestContext.Current.CancellationToken);
            writer.TemporalProbes.Add(new TemporalProbe { Id = id, Day = day, At = at, Stamp = stamp });
            writer.SaveChanges();
        }

        using var reader = ProviderTestRuntime.CreateContext();
        var stored = reader.TemporalProbes.Single(probe => probe.Id == id);

        Assert.Equal(day, stored.Day);
        Assert.Equal(at, stored.At);
        Assert.Equal(stamp, stored.Stamp);
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-DATE-TIME-TYPES-SYNC", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges", "System.Linq.Queryable.Single")]
    public async Task DateTimeOffset_PreservesOffsetWhenStored()
    {
        // Gated separately: MySQL's DATETIME keeps the instant but has no offset column, so the round trip
        // cannot preserve the offset there. The instant assertions above stay ungated.
        ProviderTestRuntime.RequireCapability("datetimeoffset-offset-roundtrip");
        var id = Guid.NewGuid();
        var stamp = new DateTimeOffset(2001, 2, 3, 4, 5, 6, TimeSpan.FromHours(-7));
        using (var writer = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(writer, TestContext.Current.CancellationToken);
            writer.TemporalProbes.Add(new TemporalProbe { Id = id, Day = new DateOnly(2001, 2, 3), At = new TimeOnly(0, 0), Stamp = stamp });
            writer.SaveChanges();
        }

        using var reader = ProviderTestRuntime.CreateContext();
        var stored = reader.TemporalProbes.Single(probe => probe.Id == id);

        Assert.Equal(stamp, stored.Stamp);
        Assert.Equal(stamp.Offset, stored.Stamp.Offset);
    }
}

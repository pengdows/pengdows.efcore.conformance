using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
public sealed class PostgreSqlIntervalTests
{
    [Fact]
    [BehavioralCoverage("EF10-POSTGRES-ARRAY-ROUNDTRIP", "Microsoft.EntityFrameworkCore.DatabaseFacade.SqlQueryRaw")]
    public async Task IntegerArray_RoundTripsAsAnArray()
    {
        RequirePostgreSql();
        await using var context = ProviderTestRuntime.CreateContext();

        var value = await context.Database.SqlQueryRaw<int[]>("SELECT ARRAY[1, 2, 3]::integer[] AS \"Value\"")
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal([1, 2, 3], value);
    }

    [Fact]
    [BehavioralCoverage("EF10-POSTGRES-INTERVAL-MICROSECOND", "Microsoft.EntityFrameworkCore.DatabaseFacade.SqlQueryRaw")]
    public async Task IntervalMicroseconds_MaterializeAsExactTimeSpanTicks()
    {
        RequirePostgreSql();
        await using var context = ProviderTestRuntime.CreateContext();

        var value = await context.Database.SqlQueryRaw<TimeSpan>("SELECT INTERVAL '1 microsecond' AS \"Value\"")
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(TimeSpan.FromTicks(10), value);
    }

    [Fact]
    [BehavioralCoverage("EF10-POSTGRES-INTERVAL-NULL", "Microsoft.EntityFrameworkCore.DatabaseFacade.SqlQueryRaw")]
    public async Task NullInterval_MaterializesAsNullTimeSpan()
    {
        RequirePostgreSql();
        await using var context = ProviderTestRuntime.CreateContext();

        var value = await context.Database.SqlQueryRaw<TimeSpan?>("SELECT NULL::interval AS \"Value\"")
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Null(value);
    }

    private static void RequirePostgreSql()
    {
        if (!ProviderTestRuntime.Adapter.Name.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Skip("PostgreSQL interval behavior is specific to PostgreSQL providers.");
        }
    }
}

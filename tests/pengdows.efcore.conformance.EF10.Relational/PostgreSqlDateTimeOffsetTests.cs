using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
public sealed class PostgreSqlDateTimeOffsetTests
{
    [Fact]
    [BehavioralCoverage("EF10-POSTGRES-TIMESTAMPTZ-UTC-ONLY", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync")]
    public async Task NonUtcDateTimeOffset_IsRejectedForTimestampWithTimeZone()
    {
        RequirePostgreSql();
        await using (var setup = CreateContext())
        {
            await setup.Database.ExecuteSqlRawAsync(
                "DROP TABLE IF EXISTS \"EF10_DateTimeOffsetOffsetProbe\"", TestContext.Current.CancellationToken);
            await setup.Database.ExecuteSqlRawAsync(
                "CREATE TABLE \"EF10_DateTimeOffsetOffsetProbe\" (\"Id\" integer PRIMARY KEY, \"Value\" timestamp with time zone NOT NULL)",
                TestContext.Current.CancellationToken);
        }

        try
        {
            await using var context = CreateContext();
            context.Rows.Add(new DateTimeOffsetProbe
            {
                Id = 1,
                Value = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.FromHours(-8))
            });

            await Assert.ThrowsAsync<DbUpdateException>(
                () => context.SaveChangesAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            await using var cleanup = CreateContext();
            await cleanup.Database.ExecuteSqlRawAsync(
                "DROP TABLE IF EXISTS \"EF10_DateTimeOffsetOffsetProbe\"", TestContext.Current.CancellationToken);
        }
    }

    private static void RequirePostgreSql()
    {
        if (!ProviderTestRuntime.Adapter.Name.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Skip("UTC-only timestamptz parameter behavior is specific to PostgreSQL providers.");
        }
    }

    private static DateTimeOffsetContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<DateTimeOffsetContext>();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        return new DateTimeOffsetContext(options.Options);
    }

    private sealed class DateTimeOffsetProbe
    {
        public int Id { get; set; }
        public DateTimeOffset Value { get; set; }
    }

    private sealed class DateTimeOffsetContext(DbContextOptions<DateTimeOffsetContext> options) : DbContext(options)
    {
        public DbSet<DateTimeOffsetProbe> Rows => Set<DateTimeOffsetProbe>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<DateTimeOffsetProbe>(entity =>
            {
                entity.ToTable("EF10_DateTimeOffsetOffsetProbe");
                entity.HasKey(row => row.Id);
                entity.Property(row => row.Value).HasColumnType("timestamp with time zone");
            });
    }
}

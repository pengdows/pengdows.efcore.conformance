using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
public sealed class PostgreSqlInfinityTests
{
    [Fact]
    [BehavioralCoverage("EF10-POSTGRES-INFINITY-DATE-TIME", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync", "Microsoft.EntityFrameworkCore.Query.IAsyncQueryProvider.ExecuteAsync")]
    public async Task Date_and_timestamp_extremes_RoundTrip_as_postgresql_infinity()
    {
        if (!ProviderTestRuntime.Adapter.Name.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Skip("PostgreSQL date and timestamp infinity values are provider-specific.");
        }

        var table = $"ef10_pg_infinity_{Guid.NewGuid():N}";
        await using (var setup = CreateContext(table))
        {
            setup.Database.OpenConnection();
            await using var command = setup.Database.GetDbConnection().CreateCommand();
            command.CommandText = $"CREATE TABLE \"{table}\" (\"Id\" integer PRIMARY KEY, \"Timestamp\" timestamp without time zone NOT NULL, \"TimestampTz\" timestamp with time zone NOT NULL, \"Date\" date NOT NULL)";
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        try
        {
            await using (var write = CreateContext(table))
            {
                write.Rows.AddRange(
                    new InfinityRow
                    {
                        Id = 1,
                        Timestamp = DateTime.MinValue,
                        TimestampTz = DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc),
                        Date = DateOnly.MinValue
                    },
                    new InfinityRow
                    {
                        Id = 2,
                        Timestamp = DateTime.MaxValue,
                        TimestampTz = DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc),
                        Date = DateOnly.MaxValue
                    });
                await write.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            await using var verify = CreateContext(table);
            verify.Database.OpenConnection();
            await using (var rawCommand = verify.Database.GetDbConnection().CreateCommand())
            {
                rawCommand.CommandText = $"SELECT \"Timestamp\"::text, \"TimestampTz\"::text, \"Date\"::text FROM \"{table}\" WHERE \"Id\" = 2";
                await using var rawReader = await rawCommand.ExecuteReaderAsync(TestContext.Current.CancellationToken);
                Assert.True(await rawReader.ReadAsync(TestContext.Current.CancellationToken));
                Assert.Equal("infinity", rawReader.GetString(0));
                Assert.Equal("infinity", rawReader.GetString(1));
                Assert.Equal("infinity", rawReader.GetString(2));
            }

            var min = await verify.Rows.AsNoTracking().SingleAsync(row => row.Id == 1, TestContext.Current.CancellationToken);
            var max = await verify.Rows.AsNoTracking().SingleAsync(row => row.Id == 2, TestContext.Current.CancellationToken);
            Assert.Equal(DateTime.MinValue, min.Timestamp);
            Assert.Equal(DateTime.MaxValue, max.Timestamp);
            Assert.Equal(DateTime.MinValue, min.TimestampTz);
            Assert.Equal(DateTime.MaxValue, max.TimestampTz);
            Assert.Equal(DateOnly.MinValue, min.Date);
            Assert.Equal(DateOnly.MaxValue, max.Date);

            Assert.True(await verify.Rows.AnyAsync(row => row.Timestamp == DateTime.MaxValue, TestContext.Current.CancellationToken));
            Assert.True(await verify.Rows.AnyAsync(row => row.TimestampTz == DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc), TestContext.Current.CancellationToken));
            Assert.True(await verify.Rows.AnyAsync(row => row.Date == DateOnly.MaxValue, TestContext.Current.CancellationToken));
        }
        finally
        {
            await using var cleanup = CreateContext(table);
            cleanup.Database.OpenConnection();
            await using var command = cleanup.Database.GetDbConnection().CreateCommand();
            command.CommandText = $"DROP TABLE IF EXISTS \"{table}\"";
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }
    }

    private static InfinityContext CreateContext(string table)
    {
        var options = new DbContextOptionsBuilder<InfinityContext>();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        return new InfinityContext(options.Options, table);
    }

    private sealed class InfinityRow
    {
        public int Id { get; set; }
        public DateTime Timestamp { get; set; }
        public DateTime TimestampTz { get; set; }
        public DateOnly Date { get; set; }
    }

    private sealed class InfinityContext(DbContextOptions<InfinityContext> options, string table) : DbContext(options)
    {
        public DbSet<InfinityRow> Rows => Set<InfinityRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<InfinityRow>(entity =>
            {
                entity.ToTable(table);
                entity.HasKey(row => row.Id);
                entity.Property(row => row.Timestamp).HasColumnType("timestamp without time zone");
                entity.Property(row => row.TimestampTz).HasColumnType("timestamp with time zone");
                entity.Property(row => row.Date).HasColumnType("date");
            });
    }
}

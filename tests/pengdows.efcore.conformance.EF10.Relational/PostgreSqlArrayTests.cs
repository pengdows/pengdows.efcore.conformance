using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
public sealed class PostgreSqlArrayTests
{
    [Fact]
    [BehavioralCoverage("EF10-POSTGRES-INTEGER-ARRAY-CONTAINS", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync", "Microsoft.EntityFrameworkCore.Query.IAsyncQueryProvider.ExecuteAsync")]
    public async Task IntegerArrayColumnsAndParameters_SupportContainsQueries()
    {
        RequirePostgreSql();
        var suffix = Guid.NewGuid().ToString("N");
        var tableName = $"ef10_integer_arrays_{suffix}";
        await using (var setup = CreateContext(tableName))
        {
            setup.Database.OpenConnection();
            await using var command = setup.Database.GetDbConnection().CreateCommand();
            command.CommandText = $"CREATE TABLE \"{tableName}\" (\"Id\" integer PRIMARY KEY, \"Values\" integer[] NOT NULL, \"Labels\" character varying[] NOT NULL, \"Flags\" boolean[] NOT NULL, \"States\" text[] NOT NULL, \"NullableStates\" text[] NOT NULL)";
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        try
        {
            await using (var write = CreateContext(tableName))
            {
                write.Rows.AddRange(
                    new IntegerArrayRow { Id = 1, Values = [2, 4, 8], Labels = ["red", "blue"], Flags = [true, false] },
                    new IntegerArrayRow
                    {
                        Id = 2,
                        Values = [3, 5, 7],
                        Labels = ["green", "yellow"],
                        Flags = [false, true],
                        States = [ArrayState.Ready, ArrayState.Done],
                        NullableStates = [ArrayState.Ready, null, ArrayState.Done]
                    });
                await write.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            await using var verify = CreateContext(tableName);
            var columnMatches = await verify.Rows.AsNoTracking()
                .Where(row => row.Values.Contains(5))
                .Select(row => row.Id)
                .ToListAsync(TestContext.Current.CancellationToken);
            var stringMatches = await verify.Rows.AsNoTracking()
                .Where(row => row.Labels.Contains("green"))
                .Select(row => row.Id)
                .ToListAsync(TestContext.Current.CancellationToken);
            var booleanMatches = await verify.Rows.AsNoTracking()
                .Where(row => row.Flags.Contains(true))
                .OrderBy(row => row.Id)
                .Select(row => row.Id)
                .ToListAsync(TestContext.Current.CancellationToken);
            var converted = await verify.Rows.AsNoTracking().SingleAsync(row => row.Id == 2, TestContext.Current.CancellationToken);
            var convertedMatches = await verify.Rows.AsNoTracking()
                .Where(row => row.States.Contains(ArrayState.Done))
                .Select(row => row.Id)
                .ToListAsync(TestContext.Current.CancellationToken);
            var requested = new[] { 1, 2 };
            var parameterMatches = await verify.Rows.AsNoTracking()
                .Where(row => requested.Contains(row.Id))
                .OrderBy(row => row.Id)
                .Select(row => row.Values)
                .ToListAsync(TestContext.Current.CancellationToken);

            Assert.Equal([2], columnMatches);
            Assert.Equal([2], stringMatches);
            Assert.Equal([1, 2], booleanMatches);
            Assert.Equal([ArrayState.Ready, ArrayState.Done], converted.States);
            Assert.Equal([ArrayState.Ready, null, ArrayState.Done], converted.NullableStates);
            Assert.Equal([2], convertedMatches);
            Assert.Equal([[2, 4, 8], [3, 5, 7]], parameterMatches);

            var updated = await verify.Rows.SingleAsync(row => row.Id == 2, TestContext.Current.CancellationToken);
            updated.States = [ArrayState.Done, ArrayState.Ready];
            updated.NullableStates = [null, ArrayState.Done];
            await verify.SaveChangesAsync(TestContext.Current.CancellationToken);
            verify.ChangeTracker.Clear();
            var roundTrippedUpdate = await verify.Rows.AsNoTracking().SingleAsync(row => row.Id == 2, TestContext.Current.CancellationToken);
            Assert.Equal([ArrayState.Done, ArrayState.Ready], roundTrippedUpdate.States);
            Assert.Equal([null, ArrayState.Done], roundTrippedUpdate.NullableStates);
        }
        finally
        {
            await using var cleanup = CreateContext(tableName);
            cleanup.Database.OpenConnection();
            await using var command = cleanup.Database.GetDbConnection().CreateCommand();
            command.CommandText = $"DROP TABLE IF EXISTS \"{tableName}\"";
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }
    }

    private static void RequirePostgreSql()
    {
        if (!ProviderTestRuntime.Adapter.Name.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Skip("PostgreSQL native integer arrays are provider-specific.");
        }
    }

    private static IntegerArrayContext CreateContext(string tableName)
    {
        var options = new DbContextOptionsBuilder<IntegerArrayContext>();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        return new IntegerArrayContext(options.Options, tableName);
    }

    private sealed class IntegerArrayRow
    {
        public int Id { get; set; }
        public int[] Values { get; set; } = [];
        public string[] Labels { get; set; } = [];
        public bool[] Flags { get; set; } = [];
        public ArrayState[] States { get; set; } = [];
        public ArrayState?[] NullableStates { get; set; } = [];
    }

    private enum ArrayState
    {
        Ready,
        Done
    }

    private sealed class IntegerArrayContext(DbContextOptions<IntegerArrayContext> options, string tableName) : DbContext(options)
    {
        public DbSet<IntegerArrayRow> Rows => Set<IntegerArrayRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<IntegerArrayRow>(entity =>
            {
                entity.ToTable(tableName);
                entity.HasKey(row => row.Id);
                entity.Property(row => row.Values).HasColumnType("integer[]");
                entity.Property(row => row.Labels).HasColumnType("character varying[]");
                entity.Property(row => row.Flags).HasColumnType("boolean[]");
                entity.PrimitiveCollection(row => row.States)
                    .HasColumnType("text[]")
                    .ElementType()
                    .HasConversion<string>();
                entity.PrimitiveCollection(row => row.NullableStates)
                    .HasColumnType("text[]")
                    .ElementType()
                    .HasConversion<string>();
            });
    }
}

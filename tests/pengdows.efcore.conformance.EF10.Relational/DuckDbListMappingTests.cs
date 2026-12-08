using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

public sealed class DuckDbListMappingTests
{
    [Fact]
    public async Task Native_list_round_trips_queries_and_detects_in_place_mutation()
    {
        var adapter = ProviderTestRuntime.Adapter as IDuckDbListMappingTestAdapter
            ?? SkipForNonDuckDbProvider();
        var options = new DbContextOptionsBuilder<ListContext>();
        adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        await using (var context = new ListContext(options.Options, adapter))
        {
            var cancellationToken = TestContext.Current.CancellationToken;
            await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS ef10conformanceduckdblist", cancellationToken);
            var createScript = context.Database.GenerateCreateScript();
            Assert.Contains("INTEGER[]", createScript, StringComparison.OrdinalIgnoreCase);
            await context.Database.ExecuteSqlRawAsync(createScript, cancellationToken);

            context.Rows.AddRange(
                new ListRow { Id = 1, Values = [int.MinValue, 3, 42, int.MaxValue] },
                new ListRow { Id = 2, Values = [] },
                new ListRow { Id = 3, Values = null });
            await context.SaveChangesAsync(cancellationToken);

            context.ChangeTracker.Clear();
            var expected = new[] { int.MinValue, 3, 42, int.MaxValue };
            Assert.Equal(expected, await context.Rows.AsNoTracking().Where(row => row.Id == 1).Select(row => row.Values).SingleAsync(cancellationToken));
            Assert.Equal(1, await context.Rows.CountAsync(row => row.Values!.Contains(42), cancellationToken));
            Assert.Equal(4, await context.Rows.Where(row => row.Id == 1).Select(row => row.Values!.Count).SingleAsync(cancellationToken));
            Assert.Equal(42, await context.Rows.Where(row => row.Id == 1).Select(row => row.Values![2]).SingleAsync(cancellationToken));
            Assert.Empty(await context.Rows.Where(row => row.Id == 2).Select(row => row.Values!).SingleAsync(cancellationToken));
            Assert.Null(await context.Rows.Where(row => row.Id == 3).Select(row => row.Values).SingleAsync(cancellationToken));

            var tracked = await context.Rows.SingleAsync(row => row.Id == 1, cancellationToken);
            tracked.Values![1] = -9;
            await context.SaveChangesAsync(cancellationToken);
            context.ChangeTracker.Clear();
            Assert.Equal(
                new[] { int.MinValue, -9, 42, int.MaxValue },
                await context.Rows.AsNoTracking().Where(row => row.Id == 1).Select(row => row.Values).SingleAsync(cancellationToken));
            await context.Database.ExecuteSqlRawAsync("DROP TABLE ef10conformanceduckdblist", cancellationToken);
        }
    }

    private static IDuckDbListMappingTestAdapter SkipForNonDuckDbProvider()
    {
        Assert.Skip("Native DuckDB LIST mapping is provider-specific and not exposed by this adapter.");
        throw new InvalidOperationException("Unreachable after Assert.Skip.");
    }

    private sealed class ListContext(DbContextOptions<ListContext> options, IDuckDbListMappingTestAdapter adapter) : DbContext(options)
    {
        public DbSet<ListRow> Rows => Set<ListRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var row = modelBuilder.Entity<ListRow>();
            row.ToTable("ef10conformanceduckdblist");
            row.HasKey(value => value.Id);
            row.Property(value => value.Id).ValueGeneratedNever();
            adapter.ConfigureListMapping(row.Property(value => value.Values));
        }
    }

    private sealed class ListRow
    {
        public int Id { get; set; }
        public List<int>? Values { get; set; } = [];
    }
}

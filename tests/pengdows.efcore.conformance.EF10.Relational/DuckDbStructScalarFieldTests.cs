using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

public sealed class DuckDbStructScalarFieldTests
{
    [Fact]
    public async Task Entity_scalar_properties_round_trip_inside_a_native_struct()
    {
        var adapter = ProviderTestRuntime.Adapter as IStructMappingTestAdapter
            ?? SkipForNonDuckDbProvider();
        var options = new DbContextOptionsBuilder<ScalarContext>();
        adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        await using var context = new ScalarContext(options.Options, adapter);
        var cancellationToken = TestContext.Current.CancellationToken;

        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS ef10conformanceduckdbstructscalar", cancellationToken);
        await context.Database.ExecuteSqlRawAsync(context.Database.GenerateCreateScript(), cancellationToken);
        var columns = await DuckDbCatalog.ColumnsAsync(context, "ef10conformanceduckdbstructscalar", cancellationToken);
        var metadata = Assert.Contains("metadata", columns);
        Assert.StartsWith("STRUCT(", metadata, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("profile", metadata, StringComparison.OrdinalIgnoreCase);

        context.Rows.Add(new ScalarRow { Id = 1, Code = "A1", Level = 7 });
        await context.SaveChangesAsync(cancellationToken);
        context.ChangeTracker.Clear();

        var loaded = await context.Rows.AsNoTracking().SingleAsync(row => row.Code == "A1", cancellationToken);
        Assert.Equal("A1", loaded.Code);
        Assert.Equal(7, loaded.Level);
        Assert.Equal(7, await context.Rows.Where(row => row.Code == "A1").Select(row => row.Level).SingleAsync(cancellationToken));

        var tracked = await context.Rows.SingleAsync(row => row.Id == 1, cancellationToken);
        tracked.Level = 11;
        await context.SaveChangesAsync(cancellationToken);
        context.ChangeTracker.Clear();
        Assert.Equal(11, await context.Rows.Where(row => row.Code == "A1").Select(row => row.Level).SingleAsync(cancellationToken));

        await context.Database.ExecuteSqlRawAsync("DROP TABLE ef10conformanceduckdbstructscalar", cancellationToken);
    }

    private static IStructMappingTestAdapter SkipForNonDuckDbProvider()
    {
        Assert.Skip("DuckDB scalar-to-STRUCT field mapping is provider-specific and not exposed by this adapter.");
        throw new InvalidOperationException("Unreachable after Assert.Skip.");
    }

    private sealed class ScalarContext(DbContextOptions<ScalarContext> options, IStructMappingTestAdapter adapter) : DbContext(options)
    {
        public DbSet<ScalarRow> Rows => Set<ScalarRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var row = modelBuilder.Entity<ScalarRow>();
            row.ToTable("ef10conformanceduckdbstructscalar");
            row.HasKey(value => value.Id);
            row.Property(value => value.Id).ValueGeneratedNever();
            adapter.ConfigureScalarStructField(row.Property(value => value.Code), "metadata", "sku", "profile");
            adapter.ConfigureScalarStructField(row.Property(value => value.Level), "metadata", null, "profile");
        }
    }

    private sealed class ScalarRow
    {
        public int Id { get; set; }
        public string Code { get; set; } = "";
        public int Level { get; set; }
    }
}

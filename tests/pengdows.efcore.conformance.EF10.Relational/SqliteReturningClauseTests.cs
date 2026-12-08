using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
public sealed class SqliteReturningClauseTests
{
    private const string TableName = "EF10_ReturningTriggerProbe";

    [Fact]
    [BehavioralCoverage("EF10-GENERATED-KEYS-ASYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder.ValueGeneratedOnAddOrUpdate", "Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions.HasDefaultValue", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync")]
    public async Task InsertTriggerChangesGeneratedValueWithReturningDisabledAsynchronously()
    {
        RequireSqlite();
        var row = new ReturningTriggerProbe { Name = "async" };
        try
        {
            await using (var context = CreateContext())
            {
                await RecreateTableAsync(context);
                context.Add(row);
                Assert.Equal(1, await context.SaveChangesAsync(TestContext.Current.CancellationToken));
            }

            await using var verify = CreateContext();
            var stored = await verify.ReturningTriggerProbes.AsNoTracking()
                .SingleAsync(item => item.Id == row.Id, TestContext.Current.CancellationToken);
            Assert.Equal("trigger updated", row.GeneratedValue);
            Assert.Equal("trigger updated", stored.GeneratedValue);
        }
        finally
        {
            await using var cleanup = CreateContext();
            await DropTableAsync(cleanup);
        }
    }

    [Fact]
    [BehavioralCoverage("EF10-GENERATED-KEYS-SYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder.ValueGeneratedOnAddOrUpdate", "Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions.HasDefaultValue", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges")]
    public async Task InsertTriggerChangesGeneratedValueWithReturningDisabledSynchronously()
    {
        RequireSqlite();
        var row = new ReturningTriggerProbe { Name = "sync" };
        try
        {
            await using (var context = CreateContext())
            {
                await RecreateTableAsync(context);
                context.Add(row);
                Assert.Equal(1, context.SaveChanges());
            }

            await using var verify = CreateContext();
            var stored = verify.ReturningTriggerProbes.AsNoTracking().Single(item => item.Id == row.Id);
            Assert.Equal("trigger updated", row.GeneratedValue);
            Assert.Equal("trigger updated", stored.GeneratedValue);
        }
        finally
        {
            await using var cleanup = CreateContext();
            await DropTableAsync(cleanup);
        }
    }

    private static void RequireSqlite()
    {
        if (!ProviderTestRuntime.Adapter.Name.Contains("SQLite", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Skip("The RETURNING-clause trigger behavior is specific to SQLite providers.");
        }
    }

    private static ReturningProbeContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ReturningProbeContext>();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        return new ReturningProbeContext(options.Options);
    }

    private static async Task RecreateTableAsync(ReturningProbeContext context)
    {
        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS \"EF10_ReturningTriggerProbe\"", TestContext.Current.CancellationToken);
        await context.Database.ExecuteSqlRawAsync(context.Database.GenerateCreateScript(), TestContext.Current.CancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER \"EF10_ReturningTriggerProbe_AfterInsert\" AFTER INSERT ON \"EF10_ReturningTriggerProbe\" BEGIN UPDATE \"EF10_ReturningTriggerProbe\" SET \"GeneratedValue\" = 'trigger updated' WHERE \"Id\" = NEW.\"Id\"; END",
            TestContext.Current.CancellationToken);
    }

    private static Task<int> DropTableAsync(ReturningProbeContext context)
        => context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS \"EF10_ReturningTriggerProbe\"", TestContext.Current.CancellationToken);

    private sealed class ReturningTriggerProbe
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? GeneratedValue { get; set; }
    }

    private sealed class ReturningProbeContext(DbContextOptions<ReturningProbeContext> options) : DbContext(options)
    {
        public DbSet<ReturningTriggerProbe> ReturningTriggerProbes => Set<ReturningTriggerProbe>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ReturningTriggerProbe>(entity =>
            {
                entity.ToTable(TableName);
                entity.HasAnnotation("Sqlite:UseSqlReturningClause", false);
                entity.Property(item => item.GeneratedValue)
                    .HasDefaultValue("initial")
                    .ValueGeneratedOnAddOrUpdate();
            });
        }
    }
}

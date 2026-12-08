using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class AsyncCancellationTests
{
    private static readonly string CancellationTable = $"ef10_cancel_{Guid.NewGuid():N}"[..20];

    [Fact]
    [BehavioralCoverage("EF10-ASYNC-QUERY-CANCELLATION", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task ToListAsync_ObservesCancellationBeforeReturningResults()
    {
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.InitializeAsync(context, TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.People
            .Where(person => person.Age > 0)
            .ToListAsync(cancellation.Token));
    }

    [Fact]
    [BehavioralCoverage("EF10-ASYNC-QUERY-CANCELLATION-DURING-ENUMERATION", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsAsyncEnumerable", "System.Collections.Generic.IAsyncEnumerator`1.MoveNextAsync")]
    public async Task AsyncEnumeration_ObservesCancellationAfterReturningAnItemAndContextRemainsUsable()
    {
        var batch = $"cancel during enumeration {Guid.NewGuid():N}";
        const int rowCount = 1024;
        var payload = new string('x', 4096);
        await using (var seed = CreateCancellationContext())
        {
            await DropCancellationTableAsync(seed, TestContext.Current.CancellationToken);
            await seed.Database.ExecuteSqlRawAsync(seed.Database.GenerateCreateScript(), TestContext.Current.CancellationToken);
            seed.Rows.AddRange(Enumerable.Range(0, rowCount).Select(index => new CancellationRow
            {
                Id = index + 1,
                Name = $"{batch}-{index:D4}-{payload}",
                Age = index
            }));
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        try
        {
            await using var context = CreateCancellationContext();
            using var cancellation = new CancellationTokenSource();
            await using (var enumerator = context.Rows.AsNoTracking()
            .Where(person => person.Name.StartsWith(batch))
            .OrderBy(person => person.Id)
            .AsAsyncEnumerable()
            .GetAsyncEnumerator(cancellation.Token))
            {
                Assert.True(await enumerator.MoveNextAsync());
                cancellation.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => enumerator.MoveNextAsync().AsTask());
            }

            Assert.Equal(rowCount, await context.Rows.AsNoTracking()
                .CountAsync(person => person.Name.StartsWith(batch), TestContext.Current.CancellationToken));
        }
        finally
        {
            await using var cleanup = CreateCancellationContext();
            await DropCancellationTableAsync(cleanup, CancellationToken.None);
        }
    }

    [Fact]
    [BehavioralCoverage("EF10-ASYNC-SAVE-CANCELLATION", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync")]
    public async Task SaveChangesAsync_ObservesCancellationWithoutPersistingThePendingEntity()
    {
        var id = Guid.NewGuid();
        await using (var write = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(write, TestContext.Current.CancellationToken);
            write.People.Add(new Person { Id = id, Name = $"cancelled save {id:N}", Age = 42 });
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                write.SaveChangesAsync(cancellation.Token));
        }

        await using var verify = ProviderTestRuntime.CreateContext();
        Assert.False(await verify.People.IgnoreQueryFilters().AnyAsync(
            person => person.Id == id,
            TestContext.Current.CancellationToken));
    }

    private static CancellationContext CreateCancellationContext()
    {
        var options = new DbContextOptionsBuilder<CancellationContext>();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        return new CancellationContext(options.Options);
    }

    private static async Task DropCancellationTableAsync(CancellationContext context, CancellationToken cancellationToken)
    {
        await context.Database.OpenConnectionAsync(cancellationToken);
        var helper = context.GetService<ISqlGenerationHelper>();
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = $"DROP TABLE IF EXISTS {helper.DelimitIdentifier(CancellationTable)}";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private sealed class CancellationContext(DbContextOptions<CancellationContext> options) : DbContext(options)
    {
        public DbSet<CancellationRow> Rows => Set<CancellationRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<CancellationRow>(entity =>
            {
                entity.ToTable(CancellationTable);
                entity.HasKey(row => row.Id);
                entity.Property(row => row.Id).ValueGeneratedNever();
            });
    }

    private sealed class CancellationRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Age { get; set; }
    }
}

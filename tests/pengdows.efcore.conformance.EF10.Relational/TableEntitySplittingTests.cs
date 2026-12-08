using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class TableEntitySplittingTests
{
    // Keep the longest generated table name below MySQL's 64-character identifier limit.
    private static readonly string TableSuffix = Guid.NewGuid().ToString("N")[..12];
    [Fact]
    [BehavioralCoverage("EF10-MODEL-TABLE-SPLITTING-SYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<TEntity> SplitToTable<TEntity>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<TEntity> entityTypeBuilder, System.String name, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.SplitTableBuilder<TEntity>> buildAction) where TEntity : class", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges", "System.Linq.Queryable.Single")]
    public void EntitySplitAcrossTables_RoundTripsSynchronously()
    {
        var record = new SplitRecord { Id = Guid.NewGuid(), Name = "sync split", Notes = "secondary table" };
        using (var write = CreateSplitSyncContext())
        {
            CreateSchema(write);
            write.Rows.Add(record);
            Assert.Equal(2, write.SaveChanges());
        }

        using var verify = CreateSplitSyncContext();
        var actual = verify.Rows.AsNoTracking().Single(item => item.Id == record.Id);
        Assert.Equal(record.Name, actual.Name);
        Assert.Equal(record.Notes, actual.Notes);
    }

    [Fact]
    [BehavioralCoverage("EF10-MODEL-TABLE-SPLITTING-ASYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<TEntity> SplitToTable<TEntity>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<TEntity> entityTypeBuilder, System.String name, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.SplitTableBuilder<TEntity>> buildAction) where TEntity : class", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task EntitySplitAcrossTables_RoundTripsAsynchronously()
    {
        var record = new SplitRecord { Id = Guid.NewGuid(), Name = "async split", Notes = "secondary table" };
        await using (var write = CreateSplitAsyncContext())
        {
            await CreateSchemaAsync(write);
            write.Rows.Add(record);
            Assert.Equal(2, await write.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        await using var verify = CreateSplitAsyncContext();
        var actual = await verify.Rows.AsNoTracking().SingleAsync(item => item.Id == record.Id, TestContext.Current.CancellationToken);
        Assert.Equal(record.Name, actual.Name);
        Assert.Equal(record.Notes, actual.Notes);
    }

    [Fact]
    [BehavioralCoverage("EF10-MODEL-TABLE-SHARING-SYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder.ToTable", "Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder.HasOne", "Microsoft.EntityFrameworkCore.Metadata.Builders.ReferenceNavigationBuilder.WithOne", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges", "System.Linq.Queryable.Single")]
    public void TwoEntityTypesSharingOneTable_RoundTripSynchronously()
    {
        var id = Guid.NewGuid();
        using (var write = CreateSharedSyncContext())
        {
            CreateSchema(write);
            write.Rows.Add(new SharedTableRecord { Id = id, Name = "sync shared", Details = new SharedTableDetails { Id = id, Notes = "joined detail" } });
            Assert.Equal(1, write.SaveChanges());
        }

        using var verify = CreateSharedSyncContext();
        var actual = verify.Rows.AsNoTracking().Include(item => item.Details).Single(item => item.Id == id);
        Assert.Equal("sync shared", actual.Name);
        Assert.Equal("joined detail", actual.Details!.Notes);
    }

    [Fact]
    [BehavioralCoverage("EF10-MODEL-TABLE-SHARING-ASYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder.ToTable", "Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder.HasOne", "Microsoft.EntityFrameworkCore.Metadata.Builders.ReferenceNavigationBuilder.WithOne", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task TwoEntityTypesSharingOneTable_RoundTripAsynchronously()
    {
        var id = Guid.NewGuid();
        await using (var write = CreateSharedAsyncContext())
        {
            await CreateSchemaAsync(write);
            write.Rows.Add(new SharedTableRecord { Id = id, Name = "async shared", Details = new SharedTableDetails { Id = id, Notes = "joined detail" } });
            Assert.Equal(1, await write.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        await using var verify = CreateSharedAsyncContext();
        var actual = await verify.Rows.AsNoTracking().Include(item => item.Details).SingleAsync(item => item.Id == id, TestContext.Current.CancellationToken);
        Assert.Equal("async shared", actual.Name);
        Assert.Equal("joined detail", actual.Details!.Notes);
    }

    private static SplitSyncContext CreateSplitSyncContext()
    {
        var options = new DbContextOptionsBuilder<SplitSyncContext>();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        return new SplitSyncContext(options.Options);
    }

    private static SplitAsyncContext CreateSplitAsyncContext()
    {
        var options = new DbContextOptionsBuilder<SplitAsyncContext>();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        return new SplitAsyncContext(options.Options);
    }

    private static SharedSyncContext CreateSharedSyncContext()
    {
        var options = new DbContextOptionsBuilder<SharedSyncContext>();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        return new SharedSyncContext(options.Options);
    }

    private static SharedAsyncContext CreateSharedAsyncContext()
    {
        var options = new DbContextOptionsBuilder<SharedAsyncContext>();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        return new SharedAsyncContext(options.Options);
    }

    private static void CreateSchema(DbContext context) => context.Database.ExecuteSqlRaw(context.Database.GenerateCreateScript());

    private static Task CreateSchemaAsync(DbContext context) => context.Database.ExecuteSqlRawAsync(context.Database.GenerateCreateScript(), TestContext.Current.CancellationToken);

    private abstract class SplitContextBase<TContext>(DbContextOptions<TContext> options) : DbContext(options) where TContext : DbContext
    {
        public DbSet<SplitRecord> Rows => Set<SplitRecord>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<SplitRecord>(entity =>
            {
                entity.ToTable($"ef10conformance_split_{typeof(TContext).Name}_{TableSuffix}");
                entity.HasKey(row => row.Id);
                entity.Property(row => row.Id).HasColumnName("id");
                entity.Property(row => row.Name).HasColumnName("name");
                entity.SplitToTable($"ef10conformance_split_notes_{typeof(TContext).Name}_{TableSuffix}", table => table.Property(row => row.Notes).HasColumnName("notes"));
            });
        }
    }

    private sealed class SplitSyncContext(DbContextOptions<SplitSyncContext> options) : SplitContextBase<SplitSyncContext>(options) { }
    private sealed class SplitAsyncContext(DbContextOptions<SplitAsyncContext> options) : SplitContextBase<SplitAsyncContext>(options) { }

    private abstract class SharedTableContextBase<TContext>(DbContextOptions<TContext> options) : DbContext(options) where TContext : DbContext
    {
        public DbSet<SharedTableRecord> Rows => Set<SharedTableRecord>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<SharedTableRecord>(entity =>
            {
                entity.ToTable($"ef10conformance_shared_{typeof(TContext).Name}_{TableSuffix}");
                entity.HasKey(row => row.Id);
                entity.Property(row => row.Id).HasColumnName("id");
                entity.Property(row => row.Name).HasColumnName("name");
                entity.HasOne(row => row.Details).WithOne().HasForeignKey<SharedTableDetails>(detail => detail.Id);
            });
            modelBuilder.Entity<SharedTableDetails>(entity =>
            {
                entity.ToTable($"ef10conformance_shared_{typeof(TContext).Name}_{TableSuffix}");
                entity.HasKey(detail => detail.Id);
                entity.Property(detail => detail.Id).HasColumnName("id");
                entity.Property(detail => detail.Notes).HasColumnName("notes");
            });
        }
    }

    private sealed class SharedSyncContext(DbContextOptions<SharedSyncContext> options) : SharedTableContextBase<SharedSyncContext>(options) { }
    private sealed class SharedAsyncContext(DbContextOptions<SharedAsyncContext> options) : SharedTableContextBase<SharedAsyncContext>(options) { }

    private sealed class SplitRecord
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
    }

    private sealed class SharedTableRecord
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public SharedTableDetails? Details { get; set; }
    }

    private sealed class SharedTableDetails
    {
        public Guid Id { get; set; }
        public string Notes { get; set; } = string.Empty;
    }
}

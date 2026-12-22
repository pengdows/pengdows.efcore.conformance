using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

public sealed class DuckDbStructMappingTests
{
    [Fact]
    public async Task Struct_insert_reads_back_a_generated_key()
    {
        var adapter = ProviderTestRuntime.Adapter as IStructMappingTestAdapter
            ?? SkipForNonDuckDbProvider();
        var options = new DbContextOptionsBuilder<GeneratedKeyContext>();
        adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        await using var context = new GeneratedKeyContext(options.Options, adapter);
        var cancellationToken = TestContext.Current.CancellationToken;

        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS ef10conformanceduckdbstructgenerated", cancellationToken);
        await context.Database.ExecuteSqlRawAsync(context.Database.GenerateCreateScript(), cancellationToken);
        Assert.Contains(await DuckDbCatalog.ColumnTypesAsync(context, "ef10conformanceduckdbstructgenerated", cancellationToken),
            type => type.StartsWith("STRUCT(", StringComparison.OrdinalIgnoreCase));

        var row = new GeneratedRow
        {
            Value = new AddressValue
            {
                Street = "generated key",
                City = "Duckburg",
                Details = new AddressDetails { Code = "G1" }
            }
        };
        context.Rows.Add(row);
        await context.SaveChangesAsync(cancellationToken);
        Assert.True(row.Id > 0);

        context.ChangeTracker.Clear();
        var loaded = await context.Rows.AsNoTracking().SingleAsync(value => value.Id == row.Id, cancellationToken);
        Assert.Equal("generated key", loaded.Value.Street);
        Assert.Equal("Duckburg", loaded.Value.City);
        Assert.Equal("G1", loaded.Value.Details.Code);
        await context.Database.ExecuteSqlRawAsync("DROP TABLE ef10conformanceduckdbstructgenerated", cancellationToken);
    }

    [Fact]
    public async Task Complex_property_round_trips_as_a_native_struct()
    {
        var adapter = ProviderTestRuntime.Adapter as IStructMappingTestAdapter
            ?? SkipForNonDuckDbProvider();

        var options = new DbContextOptionsBuilder<StructContext>();
        adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        await using var context = new StructContext(options.Options, adapter);
        var cancellationToken = TestContext.Current.CancellationToken;

        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS ef10conformancestructmapping", cancellationToken);
        await context.Database.ExecuteSqlRawAsync(context.Database.GenerateCreateScript(), cancellationToken);
        Assert.Contains(await DuckDbCatalog.ColumnTypesAsync(context, "ef10conformancestructmapping", cancellationToken),
            type => type.StartsWith("STRUCT(", StringComparison.OrdinalIgnoreCase) && type.Contains("road", StringComparison.OrdinalIgnoreCase));

        context.Rows.Add(new StructRow
        {
            Id = 1,
            Address = new AddressValue
            {
                Street = "42 Test Way",
                City = "Duckburg",
                Details = new AddressDetails { Code = "F1" }
            }
        });
        context.Rows.Add(new StructRow { Id = 2, Address = null });
        await context.SaveChangesAsync(cancellationToken);

        context.ChangeTracker.Clear();
        var actual = await context.Rows.AsNoTracking().SingleAsync(row => row.Id == 1, cancellationToken);
        Assert.Equal("42 Test Way", actual.Address!.Street);
        Assert.Equal("Duckburg", actual.Address.City);
        Assert.Equal("F1", actual.Address.Details.Code);
        Assert.Equal(1, await context.Rows.CountAsync(row => row.Address!.City == "Duckburg", cancellationToken));
        Assert.Equal(1, await context.Rows.CountAsync(row => row.Address!.Details.Code == "F1", cancellationToken));

        var tracked = await context.Rows.SingleAsync(row => row.Id == 1, cancellationToken);
        tracked.Address!.Details.Code = "F2";
        await context.SaveChangesAsync(cancellationToken);

        context.ChangeTracker.Clear();
        var updated = await context.Rows.SingleAsync(row => row.Id == 1, cancellationToken);
        Assert.Equal("42 Test Way", updated.Address!.Street);
        Assert.Equal("Duckburg", updated.Address.City);
        Assert.Equal("F2", updated.Address.Details.Code);

        var nullStruct = await context.Rows.AsNoTracking().SingleAsync(row => row.Id == 2, cancellationToken);
        Assert.Null(nullStruct.Address);

        var toNull = await context.Rows.SingleAsync(row => row.Id == 1, cancellationToken);
        toNull.Address = null;
        await context.SaveChangesAsync(cancellationToken);
        context.ChangeTracker.Clear();
        var updatedToNull = await context.Rows.AsNoTracking().SingleAsync(row => row.Id == 1, cancellationToken);
        Assert.Null(updatedToNull.Address);

        await context.Database.ExecuteSqlRawAsync("DROP TABLE ef10conformancestructmapping", cancellationToken);
    }

    private static IStructMappingTestAdapter SkipForNonDuckDbProvider()
    {
        Assert.Skip("Native STRUCT complex mapping is provider-specific and not exposed by this adapter.");
        throw new InvalidOperationException("Unreachable after Assert.Skip.");
    }

    private sealed class StructContext(DbContextOptions<StructContext> options, IStructMappingTestAdapter adapter) : DbContext(options)
    {
        public DbSet<StructRow> Rows => Set<StructRow>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            var row = builder.Entity<StructRow>();
            row.ToTable("ef10conformancestructmapping");
            row.HasKey(value => value.Id);
            row.Property(value => value.Id).HasColumnName("id").ValueGeneratedNever();
            var address = row.ComplexProperty(value => value.Address);
            adapter.ConfigureStructMapping(address);
            address.IsRequired(false);
            var street = address.Property(value => value.Street).HasColumnName("street");
            adapter.ConfigureStructFieldName(street);
            street.IsRequired();
            address.Property(value => value.City).HasColumnName("city").IsRequired();
            var details = address.ComplexProperty(value => value.Details).IsRequired();
            adapter.ConfigureNestedStructFieldName(details);
            details.Property(value => value.Code).HasColumnName("code");
        }
    }

    private sealed class GeneratedKeyContext(DbContextOptions<GeneratedKeyContext> options, IStructMappingTestAdapter adapter) : DbContext(options)
    {
        public DbSet<GeneratedRow> Rows => Set<GeneratedRow>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            var row = builder.Entity<GeneratedRow>();
            row.ToTable("ef10conformanceduckdbstructgenerated");
            row.HasKey(value => value.Id);
            adapter.ConfigureAutoIncrement(row.Property(value => value.Id));
            var address = row.ComplexProperty(value => value.Value);
            adapter.ConfigureStructMapping(address);
            address.Property(value => value.Street).IsRequired();
            address.Property(value => value.City).IsRequired();
            address.ComplexProperty(value => value.Details).IsRequired().Property(value => value.Code);
        }
    }

    private sealed class StructRow
    {
        public int Id { get; set; }
        public AddressValue? Address { get; set; } = new();
    }

    private sealed class GeneratedRow
    {
        public int Id { get; set; }
        public AddressValue Value { get; set; } = new();
    }

    private sealed class AddressValue
    {
        public string Street { get; set; } = "";
        public string City { get; set; } = "";
        public AddressDetails Details { get; set; } = new();
    }

    private sealed class AddressDetails
    {
        public string Code { get; set; } = "";
    }
}

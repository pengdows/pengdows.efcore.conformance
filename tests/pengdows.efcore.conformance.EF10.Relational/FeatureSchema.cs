using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace pengdows.efcore.conformance.EF10.Relational;

/// <summary>
/// Tables and views for the feature tests. They belong to the shared conformance model because the
/// database is shared across the run: EnsureCreated only creates a schema when the database has no tables,
/// so a per-class context would never get its tables once another class has created any.
/// </summary>
internal static class FeatureSchema
{
    public const string ActivePeopleView = "ef10feat_active_people";

    public static void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<ConventionCode>()
            .HaveConversion<ConventionCodeConverter>()
            .HaveMaxLength(16);
    }

    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AlternateKeyAccount>(entity =>
        {
            entity.ToTable("ef10feat_alt_accounts");
            entity.HasKey(account => account.Id);
            entity.Property(account => account.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(account => account.Code).HasColumnName("code").IsRequired().HasMaxLength(40);
            entity.Property(account => account.Name).HasColumnName("name").IsRequired().HasMaxLength(120);
            entity.HasAlternateKey(account => account.Code);
        });

        modelBuilder.Entity<AlternateKeyInvoice>(entity =>
        {
            entity.ToTable("ef10feat_alt_invoices");
            entity.HasKey(invoice => invoice.Id);
            entity.Property(invoice => invoice.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(invoice => invoice.AccountCode).HasColumnName("accountcode").IsRequired().HasMaxLength(40);
            entity.Property(invoice => invoice.Number).HasColumnName("number").IsRequired().HasMaxLength(40);
            entity.HasOne(invoice => invoice.Account)
                .WithMany(account => account.Invoices)
                .HasForeignKey(invoice => invoice.AccountCode)
                .HasPrincipalKey(account => account.Code);
        });

        modelBuilder.Entity<ComputedMeasurement>(entity =>
        {
            entity.ToTable("ef10feat_measurements");
            entity.HasKey(measurement => measurement.Id);
            entity.Property(measurement => measurement.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(measurement => measurement.Width).HasColumnName("width");
            entity.Property(measurement => measurement.Height).HasColumnName("height");
            entity.Property(measurement => measurement.Area)
                .HasColumnName("area")
                .ValueGeneratedOnAddOrUpdate()
                // PostgreSQL 17 has only stored generated columns; DuckDB has only virtual ones. The observed value is the same.
                .HasComputedColumnSql("width * height", stored: ProviderTestRuntime.Adapter.Capabilities.Supports("stored-computed-columns"));
        });

        modelBuilder.Entity<TaggedRow>(entity =>
        {
            entity.ToTable("ef10feat_tagged");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(row => row.Name).HasColumnName("name").IsRequired().HasMaxLength(200);
        });

        modelBuilder.Entity<ViewPerson>(entity =>
        {
            entity.ToTable("ef10feat_view_people");
            entity.HasKey(person => person.Id);
            entity.Property(person => person.Id).ValueGeneratedNever();
            entity.Property(person => person.Name).IsRequired().HasMaxLength(120);
            entity.Property(person => person.Active);
        });

        modelBuilder.Entity<ActivePersonRow>(entity =>
        {
            entity.HasNoKey();
            entity.ToView(ActivePeopleView);
            entity.Property(row => row.Name).HasColumnName("name");
        });

        modelBuilder.Entity<TemporaryParent>(entity =>
        {
            entity.ToTable("ef10feat_temp_parents");
            entity.HasKey(parent => parent.Id);
            entity.Property(parent => parent.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(parent => parent.Name).HasColumnName("name").IsRequired().HasMaxLength(120);
        });

        modelBuilder.Entity<TemporaryChild>(entity =>
        {
            entity.ToTable("ef10feat_temp_children");
            entity.HasKey(child => child.Id);
            entity.Property(child => child.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(child => child.ParentId).HasColumnName("parentid");
            entity.Property(child => child.Label).HasColumnName("label").IsRequired().HasMaxLength(120);
            entity.HasOne<TemporaryParent>().WithMany(parent => parent.Children).HasForeignKey(child => child.ParentId);
        });

        modelBuilder.Entity<ConventionRecord>(entity =>
        {
            entity.ToTable("ef10feat_conventions");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(record => record.Code).HasColumnName("code");
        });

        modelBuilder.Entity<SqlQueryPersonRow>(entity =>
        {
            entity.HasNoKey();
            entity.ToSqlQuery("SELECT name FROM ef10feat_view_people WHERE active = 1");
            entity.Property(row => row.Name).HasColumnName("name");
        });

        modelBuilder.Entity<M2MStudent>(entity =>
        {
            entity.ToTable("ef10feat_m2m_students");
            entity.HasKey(student => student.Id);
            entity.Property(student => student.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(student => student.Name).HasColumnName("name").IsRequired().HasMaxLength(120);
            entity.HasMany(student => student.Courses)
                .WithMany(course => course.Students)
                .UsingEntity(join => join.ToTable("ef10feat_m2m_enrolments"));
        });

        modelBuilder.Entity<M2MCourse>(entity =>
        {
            entity.ToTable("ef10feat_m2m_courses");
            entity.HasKey(course => course.Id);
            entity.Property(course => course.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(course => course.Title).HasColumnName("title").IsRequired().HasMaxLength(120);
        });

        modelBuilder.Entity<SplitOrder>(entity =>
        {
            entity.ToTable("ef10feat_split_orders");
            entity.HasKey(order => order.Id);
            entity.Property(order => order.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(order => order.Name).HasColumnName("name").IsRequired().HasMaxLength(120);
            entity.HasMany(order => order.Lines).WithOne().HasForeignKey(line => line.OrderId);
            entity.HasMany(order => order.Notes).WithOne().HasForeignKey(note => note.OrderId);
        });

        modelBuilder.Entity<SplitLine>(entity =>
        {
            entity.ToTable("ef10feat_split_lines");
            entity.HasKey(line => line.Id);
            entity.Property(line => line.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(line => line.OrderId).HasColumnName("orderid");
            entity.Property(line => line.Sku).HasColumnName("sku").IsRequired().HasMaxLength(40);
        });

        modelBuilder.Entity<SplitNote>(entity =>
        {
            entity.ToTable("ef10feat_split_notes");
            entity.HasKey(note => note.Id);
            entity.Property(note => note.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(note => note.OrderId).HasColumnName("orderid");
            entity.Property(note => note.Text).HasColumnName("text").IsRequired().HasMaxLength(200);
        });

        modelBuilder.Entity<TemporalProbe>(entity =>
        {
            entity.ToTable("ef10feat_temporal_probes");
            entity.HasKey(probe => probe.Id);
            entity.Property(probe => probe.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(probe => probe.Day).HasColumnName("day");
            entity.Property(probe => probe.At).HasColumnName("at");
            entity.Property(probe => probe.Stamp).HasColumnName("stamp");
        });

        // Default column mappings: a function case tests what the provider does with its own mapping of each CLR type.
        modelBuilder.Entity<FunctionProbe>(entity =>
        {
            entity.ToTable("ef10feat_function_probes");
            entity.HasKey(probe => probe.Id);
            entity.Property(probe => probe.Id).ValueGeneratedNever();
            entity.Property(probe => probe.Text).HasMaxLength(100);
            entity.Property(probe => probe.Word).HasMaxLength(100);
            entity.Property(probe => probe.Suffix).HasMaxLength(100);
            entity.Property(probe => probe.Digits).HasMaxLength(100);
        });

        modelBuilder.Entity<CompositeRegion>(entity =>
        {
            entity.ToTable("ef10feat_composite_regions");
            entity.HasKey(region => new { region.Country, region.Code });
            entity.Property(region => region.Country).HasColumnName("country").HasMaxLength(2);
            entity.Property(region => region.Code).HasColumnName("code").HasMaxLength(10);
            entity.Property(region => region.Name).HasColumnName("name").IsRequired().HasMaxLength(120);
        });

        modelBuilder.Entity<CompositeStore>(entity =>
        {
            entity.ToTable("ef10feat_composite_stores");
            entity.HasKey(store => store.Id);
            entity.Property(store => store.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(store => store.Country).HasColumnName("country").HasMaxLength(2);
            entity.Property(store => store.RegionCode).HasColumnName("regioncode").HasMaxLength(10);
            entity.Property(store => store.Name).HasColumnName("name").IsRequired().HasMaxLength(120);
            entity.HasOne(store => store.Region)
                .WithMany(region => region.Stores)
                .HasForeignKey(store => new { store.Country, store.RegionCode });
        });

        modelBuilder.Entity<StrategyRow>(entity =>
        {
            entity.ToTable("ef10feat_strategy_rows");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(row => row.Label).HasColumnName("label").IsRequired().HasMaxLength(120);
        });
    }

}

/// <summary>A CLR type with no mapping of its own; only the convention below makes it persistable.</summary>
public readonly record struct ConventionCode(string Value);

public sealed class ConventionCodeConverter() : ValueConverter<ConventionCode, string>(
    code => code.Value,
    stored => new ConventionCode(stored));

public sealed class ConventionRecord
{
    public Guid Id { get; set; }

    public ConventionCode Code { get; set; }
}

public sealed class SqlQueryPersonRow
{
    public string Name { get; set; } = "";
}

public sealed class M2MStudent
{
    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public List<M2MCourse> Courses { get; } = [];
}

public sealed class M2MCourse
{
    public Guid Id { get; set; }

    public string Title { get; set; } = "";

    public List<M2MStudent> Students { get; } = [];
}

public sealed class SplitOrder
{
    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public List<SplitLine> Lines { get; } = [];

    public List<SplitNote> Notes { get; } = [];
}

public sealed class SplitLine
{
    public Guid Id { get; set; }

    public Guid OrderId { get; set; }

    public string Sku { get; set; } = "";
}

public sealed class SplitNote
{
    public Guid Id { get; set; }

    public Guid OrderId { get; set; }

    public string Text { get; set; } = "";
}

public sealed class TemporalProbe
{
    public Guid Id { get; set; }

    public DateOnly Day { get; set; }

    public TimeOnly At { get; set; }

    public DateTimeOffset Stamp { get; set; }
}

public sealed class CompositeRegion
{
    public string Country { get; set; } = "";

    public string Code { get; set; } = "";

    public string Name { get; set; } = "";

    public List<CompositeStore> Stores { get; } = [];
}

public sealed class CompositeStore
{
    public Guid Id { get; set; }

    public string Country { get; set; } = "";

    public string RegionCode { get; set; } = "";

    public string Name { get; set; } = "";

    public CompositeRegion? Region { get; set; }
}

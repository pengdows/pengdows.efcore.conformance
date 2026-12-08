using Microsoft.EntityFrameworkCore;

namespace pengdows.efcore.conformance.MySql.Behavior;

public sealed class BehaviourRow
{
    public int Id { get; set; }

    public string? Name { get; set; }

    public bool Flag { get; set; }

    public decimal Amount { get; set; }

    public DateTime When { get; set; }
}

public sealed class GuidItem
{
    public Guid Id { get; set; }

    public string Label { get; set; } = "";
}

public enum BehaviourStatus
{
    Active,
    Retired,
}

public sealed class BehaviourEvent
{
    public int Id { get; set; }

    public DateTimeOffset Stamp { get; set; }

    public DateOnly Born { get; set; }

    public bool? Flag { get; set; }

    public string Text { get; set; } = "";

    public Guid Tag { get; set; }

    public BehaviourStatus? Status { get; set; }

    public int? Priority { get; set; }
}

public sealed class BehaviourOwner
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public List<BehaviourChild> Children { get; set; } = [];
}

public sealed class BehaviourChild
{
    public int Id { get; set; }

    public int OwnerId { get; set; }

    public string Label { get; set; } = "";

    public BehaviourOwner? Owner { get; set; }
}

public sealed class BehaviourVersioned
{
    public int Id { get; set; }

    public string Label { get; set; } = "";

    public int Version { get; set; }
}

public sealed class BehaviourTypes
{
    public int Id { get; set; }

    public int IntValue { get; set; }

    public long LongValue { get; set; }

    public short ShortValue { get; set; }

    public byte ByteValue { get; set; }

    public bool BoolValue { get; set; }

    public double DoubleValue { get; set; }

    public float FloatValue { get; set; }

    public decimal DecimalValue { get; set; }

    public string TextValue { get; set; } = "";

    public Guid GuidValue { get; set; }

    public DateTime DateTimeValue { get; set; }

    public DateOnly DateOnlyValue { get; set; }

    public TimeOnly TimeOnlyValue { get; set; }

    public byte[] BinaryValue { get; set; } = [];
}

public sealed class BehaviourContext(DbContextOptions<BehaviourContext> options) : DbContext(options)
{
    public DbSet<BehaviourRow> Rows => Set<BehaviourRow>();

    public DbSet<GuidItem> GuidItems => Set<GuidItem>();

    public DbSet<BehaviourEvent> Events => Set<BehaviourEvent>();

    public DbSet<BehaviourOwner> Owners => Set<BehaviourOwner>();

    public DbSet<BehaviourChild> Children => Set<BehaviourChild>();

    public DbSet<BehaviourVersioned> Versioned => Set<BehaviourVersioned>();

    public DbSet<BehaviourTypes> Types => Set<BehaviourTypes>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BehaviourRow>(entity =>
        {
            entity.ToTable("behaviour_rows");
            entity.Property(x => x.Amount).HasPrecision(18, 4);
        });

        modelBuilder.Entity<GuidItem>(entity => entity.ToTable("behaviour_guid_items"));

        modelBuilder.Entity<BehaviourOwner>(entity =>
        {
            entity.ToTable("behaviour_owners");
            entity.HasMany(x => x.Children).WithOne(x => x.Owner).HasForeignKey(x => x.OwnerId);
        });

        modelBuilder.Entity<BehaviourChild>(entity => entity.ToTable("behaviour_children"));

        modelBuilder.Entity<BehaviourVersioned>(entity =>
        {
            entity.ToTable("behaviour_versioned");
            entity.Property(x => x.Version).IsConcurrencyToken();
        });

        modelBuilder.Entity<BehaviourTypes>(entity =>
        {
            entity.ToTable("behaviour_types");
            entity.Property(x => x.DecimalValue).HasPrecision(18, 4);
            // No explicit column type: each provider's default DateTime mapping, so the same model runs on every database.
            entity.Property(x => x.DateTimeValue);
        });

        modelBuilder.Entity<BehaviourEvent>(entity =>
        {
            entity.ToTable("behaviour_events");
            entity.Property(x => x.Status).HasConversion<string>();
            entity.Property(x => x.Priority).HasDefaultValue(7);
        });
    }
}

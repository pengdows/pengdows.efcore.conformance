using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using System.ComponentModel;
using System.Data.Common;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

internal static class ProviderTestRuntime
{
    private static readonly Lazy<IProviderAdapter> LoadedAdapter = new(LoadAdapter);
    private static readonly Lazy<IReadOnlyList<NativeTypeProbeDefinition>> LoadedNativeTypeProbes = new(BuildNativeTypeProbes);

    public static IProviderAdapter Adapter
    {
        get
        {
            var adapter = LoadedAdapter.Value;
            adapter.Capabilities.Validate();
            return adapter;
        }
    }

    public static string ConnectionString => RequiredEnvironmentVariable("PENGDOWS_EFCORE_CONFORMANCE_CONNECTION_STRING");

    public static IReadOnlyList<NativeTypeProbeDefinition> NativeTypeProbes => LoadedNativeTypeProbes.Value;

    public static string CaseInsensitiveCollation => Adapter is ICollationTestAdapter collationAdapter
        ? collationAdapter.CaseInsensitiveCollation
        : throw new ConformanceInfrastructureException(
            $"Provider '{Adapter.Name}' declares case-insensitive collation support without a collation profile.",
            new InvalidOperationException("The adapter does not implement ICollationTestAdapter."));

    public static IIndexMetadataAdapter IndexMetadataAdapter => Adapter as IIndexMetadataAdapter
        ?? throw new ConformanceInfrastructureException(
            $"Provider '{Adapter.Name}' declares index-sort-metadata support without an index metadata reader.",
            new InvalidOperationException("The adapter does not implement IIndexMetadataAdapter."));

    public static ISchemaCommentMetadataAdapter SchemaCommentMetadataAdapter => Adapter as ISchemaCommentMetadataAdapter
        ?? throw new ConformanceInfrastructureException(
            $"Provider '{Adapter.Name}' declares schema-comments support without a comment metadata reader.",
            new InvalidOperationException("The adapter does not implement ISchemaCommentMetadataAdapter."));

    public static DbConnection CreateConnection() => Adapter is IAdoNetProviderAdapter adoNetAdapter
        ? adoNetAdapter.CreateConnection(ConnectionString)
        : throw new ConformanceInfrastructureException(
            $"Provider '{Adapter.Name}' declared external-connection support but does not expose an ADO.NET connection factory.",
            new InvalidOperationException("The adapter does not implement IAdoNetProviderAdapter."));

    public static ConformanceDbContext CreateContext(Action<DbContextOptionsBuilder<ConformanceDbContext>>? configureOptions = null)
    {
        try
        {
            var options = new DbContextOptionsBuilder<ConformanceDbContext>();
            Adapter.Configure(options, ConnectionString);
            configureOptions?.Invoke(options);
            return new ConformanceDbContext(options.Options);
        }
        catch (Exception exception) when (exception is not ConformanceInfrastructureException)
        {
            throw new ConformanceInfrastructureException("Provider adapter configuration failed.", exception);
        }
    }

    public static ConformanceDbContext CreateContext(ParameterTranslationMode collectionMode)
    {
        RequireCapability("parameterized-collection-modes");
        if (Adapter is not IParameterizedCollectionModeAdapter modeAdapter)
        {
            throw new UndeclaredCapabilityException("parameterized-collection-modes");
        }

        try
        {
            var options = new DbContextOptionsBuilder<ConformanceDbContext>();
            modeAdapter.ConfigureParameterizedCollectionMode(options, ConnectionString, collectionMode);
            return new ConformanceDbContext(options.Options);
        }
        catch (Exception exception) when (exception is not ConformanceInfrastructureException)
        {
            throw new ConformanceInfrastructureException("Provider parameterized collection mode configuration failed.", exception);
        }
    }

    public static async Task InitializeAsync(ConformanceDbContext context, CancellationToken cancellationToken)
    {
        try
        {
            await Adapter.InitializeDatabaseAsync(context, cancellationToken);
        }
        catch (Exception exception) when (exception is not ConformanceInfrastructureException)
        {
            throw new ConformanceInfrastructureException("Provider database initialization failed.", exception);
        }
    }

    public static async Task<NativeTypeTableLease> CreateNativeTypeTableAsync(
        NativeTypeProbeDefinition probe,
        string tableSuffix,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var schemaContext = CreateContext();
            await Adapter.InitializeDatabaseAsync(schemaContext, cancellationToken);
        }
        catch (Exception exception) when (exception is not ConformanceInfrastructureException)
        {
            throw new ConformanceInfrastructureException("Provider database initialization failed.", exception);
        }

        // Database provisioning uses the public EF schema API; the test never inspects the generated script.
        await using var nativeContext = CreateNativeTypeContext(probe, tableSuffix);
        var createScript = nativeContext.Database.GenerateCreateScript();
        try
        {
            await nativeContext.Database.ExecuteSqlRawAsync(createScript, cancellationToken);
        }
        catch
        {
            try
            {
                await CleanupNativeTypeTablesAsync(probe, tableSuffix, CancellationToken.None);
            }
            catch
            {
                // Preserve the creation failure; cleanup is best-effort when creation stopped partway through.
            }

            throw;
        }

        return new NativeTypeTableLease(probe, tableSuffix);
    }

    public static Task CleanupNativeTypeTablesAsync(
        NativeTypeProbeDefinition probe,
        string tableSuffix,
        CancellationToken cancellationToken)
    {
        if (Adapter is not INativeTypeTableCleanupAdapter cleanupAdapter)
        {
            throw new ConformanceInfrastructureException(
                $"Provider '{Adapter.Name}' exposes native type mappings without native test table cleanup.",
                new InvalidOperationException("The adapter does not implement INativeTypeTableCleanupAdapter."));
        }

        return cleanupAdapter.CleanupNativeTypeTablesAsync(
            ConnectionString,
            [$"{probe.NullableTableName}_{tableSuffix}", $"{probe.TableName}_{tableSuffix}"],
            cancellationToken);
    }

    // EF Core's refusal of an operator it cannot translate: an InvalidOperationException whose message says the LINQ
    // expression could not be translated. A provider that translates the operator must produce the asserted result; one
    // that cannot must refuse this way, not return a result it did not compute.
    public static bool TranslatedOrRefused<T>(Func<T> query, Action<T> assertResult)
    {
        try
        {
            assertResult(query());
            return true;
        }
#pragma warning disable RS0030 // EF gives a translation refusal no type or code of its own; any other InvalidOperationException must still fail.
        catch (InvalidOperationException ex) when (ex.Message.Contains("could not be translated", StringComparison.Ordinal))
#pragma warning restore RS0030
        {
            return false;
        }
    }

    // An isolation level is supported when the adapter declares its capability, "isolation-<level>". Without it the
    // provider must refuse the level with NotSupportedException, not run it at another level.
    public static bool SupportsIsolation(System.Data.IsolationLevel level)
        => Adapter.Capabilities.Supports("isolation-" + level.ToString().ToLowerInvariant());

    public static void RequireCapability(string feature)
    {
        var capabilities = Adapter.Capabilities;
        if (capabilities.Supports(feature))
        {
            return;
        }

        if (capabilities.UnsupportedFeatures.Contains(feature))
        {
            Assert.Skip($"Provider declares capability '{feature}' unsupported.");
        }

        throw new UndeclaredCapabilityException(feature);
    }

    public static NativeTypeConformanceDbContext CreateNativeTypeContext(NativeTypeProbeDefinition probe, string tableSuffix)
    {
        try
        {
            var options = new DbContextOptionsBuilder<NativeTypeConformanceDbContext>();
            Adapter.Configure(options, ConnectionString);
            options.ReplaceService<IModelCacheKeyFactory, ConformanceModelCacheKeyFactory>();
            return new NativeTypeConformanceDbContext(options.Options, probe, tableSuffix);
        }
        catch (Exception exception) when (exception is not ConformanceInfrastructureException)
        {
            throw new ConformanceInfrastructureException("Provider adapter configuration failed.", exception);
        }
    }

    private static IReadOnlyList<NativeTypeProbeDefinition> BuildNativeTypeProbes()
    {
        if (Adapter is not INativeTypeMappingProfile mappingProfile || Adapter is not IAdoNetProviderAdapter adoNetAdapter)
        {
            return Array.Empty<NativeTypeProbeDefinition>();
        }

        using var connection = adoNetAdapter.CreateConnection(ConnectionString);
        var discovery = AdoNetTypeDiscovery.Discover(connection, Adapter as ISupplementalTypeDiscovery);
        var discoveredTypes = discovery.Types
            .Concat(discovery.SupplementalTypes.Where(type => type.IsIndependentDiscovery))
            .ToArray();
        var mappings = mappingProfile.NativeTypeMappings
            .Where(mapping => discoveredTypes.Any(discovered =>
                string.Equals(discovered.DatabaseTypeName, mapping.DatabaseTypeName, StringComparison.OrdinalIgnoreCase) &&
                (mapping.ProviderTypeId is null || string.Equals(discovered.ProviderTypeId, mapping.ProviderTypeId, StringComparison.OrdinalIgnoreCase))))
            .Distinct()
            .ToArray();

        return mappings.Select((mapping, index) => new NativeTypeProbeDefinition(
            index,
            mapping,
            $"ef10_native_type_{index}",
            $"ef10conformance_nativetype_{index}",
            $"ef10_native_type_nullable_{index}",
            $"ef10conformance_nativetype_nullable_{index}")).ToArray();
    }

    private static IProviderAdapter LoadAdapter()
    {
        var assemblyPath = RequiredEnvironmentVariable("PENGDOWS_EFCORE_ADAPTER_ASSEMBLY");
        var typeName = RequiredEnvironmentVariable("PENGDOWS_EFCORE_ADAPTER_TYPE");
        return ProviderAdapterLoader.Load(assemblyPath, typeName);
    }

    private static string RequiredEnvironmentVariable(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Set {name} to run provider conformance tests.");
}

internal sealed class ConformanceDbContext(DbContextOptions<ConformanceDbContext> options) : DbContext(options), IConformanceContext
{
    public DbSet<Person> People => Set<Person>();

    public DbSet<AlternateKeyAccount> AlternateKeyAccounts => Set<AlternateKeyAccount>();

    public DbSet<AlternateKeyInvoice> AlternateKeyInvoices => Set<AlternateKeyInvoice>();

    public DbSet<ComputedMeasurement> ComputedMeasurements => Set<ComputedMeasurement>();

    public DbSet<TaggedRow> TaggedRows => Set<TaggedRow>();

    public DbSet<ViewPerson> ViewPeople => Set<ViewPerson>();

    public DbSet<ActivePersonRow> ActivePeople => Set<ActivePersonRow>();

    public DbSet<TemporaryParent> TemporaryParents => Set<TemporaryParent>();

    public DbSet<TemporaryChild> TemporaryChildren => Set<TemporaryChild>();

    public DbSet<StrategyRow> StrategyRows => Set<StrategyRow>();

    public DbSet<ConventionRecord> ConventionRecords => Set<ConventionRecord>();

    public DbSet<SqlQueryPersonRow> SqlQueryPeople => Set<SqlQueryPersonRow>();

    public DbSet<M2MStudent> M2MStudents => Set<M2MStudent>();

    public DbSet<M2MCourse> M2MCourses => Set<M2MCourse>();

    public DbSet<SplitOrder> SplitOrders => Set<SplitOrder>();

    public DbSet<TemporalProbe> TemporalProbes => Set<TemporalProbe>();

    public DbSet<FunctionProbe> FunctionProbes => Set<FunctionProbe>();

    public DbSet<CompositeRegion> CompositeRegions => Set<CompositeRegion>();

    public DbSet<CompositeStore> CompositeStores => Set<CompositeStore>();

    public DbSet<KeylessPersonRow> KeylessPeople => Set<KeylessPersonRow>();

    public DbSet<AttributedConfigurationRecord> AttributedConfigurationRecords => Set<AttributedConfigurationRecord>();

    public DbSet<GenericAttributedConfigurationRecord> GenericAttributedConfigurationRecords => Set<GenericAttributedConfigurationRecord>();

    public DbSet<Blog> Blogs => Set<Blog>();

    public DbSet<HierarchyNode> HierarchyNodes => Set<HierarchyNode>();

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<AccountSettings> AccountSettings => Set<AccountSettings>();

    public DbSet<Course> Courses => Set<Course>();

    public DbSet<Learner> Learners => Set<Learner>();

    public DbSet<ScalarRecord> ScalarRecords => Set<ScalarRecord>();

    public DbSet<NullableScalarRecord> NullableScalarRecords => Set<NullableScalarRecord>();

    public DbSet<TextFidelityRecord> TextFidelityRecords => Set<TextFidelityRecord>();

    public DbSet<AdditionalClrTypesRecord> AdditionalClrTypesRecords => Set<AdditionalClrTypesRecord>();

    public DbSet<TemporalTypesRecord> TemporalTypesRecords => Set<TemporalTypesRecord>();

    public DbSet<TphItem> TphItems => Set<TphItem>();
    public DbSet<TphDefaultItem> TphDefaultItems => Set<TphDefaultItem>();

    public DbSet<TptItem> TptItems => Set<TptItem>();

    public DbSet<TpcItem> TpcItems => Set<TpcItem>();

    public DbSet<ComplexRecord> ComplexRecords => Set<ComplexRecord>();

    public DbSet<OptionalComplexRecord> OptionalComplexRecords => Set<OptionalComplexRecord>();

    public DbSet<StructComplexRecord> StructComplexRecords => Set<StructComplexRecord>();

    public DbSet<OwnedAttributeRecord> OwnedAttributeRecords => Set<OwnedAttributeRecord>();

    public DbSet<BackingFieldRecord> BackingFieldRecords => Set<BackingFieldRecord>();

    public DbSet<NotifyingRecord> NotifyingRecords => Set<NotifyingRecord>();

    public DbSet<PropertyAccessRecord> PropertyAccessRecords => Set<PropertyAccessRecord>();

    public DbSet<SnapshotStrategyRecord> SnapshotStrategyRecords => Set<SnapshotStrategyRecord>();

    public DbSet<ChangingStrategyRecord> ChangingStrategyRecords => Set<ChangingStrategyRecord>();

    public DbSet<ChangingStrategyWithOriginalsRecord> ChangingStrategyWithOriginalsRecords => Set<ChangingStrategyWithOriginalsRecord>();

    public DbSet<JsonProfileRecord> JsonProfileRecords => Set<JsonProfileRecord>();

    public DbSet<JsonExecuteUpdateRecord> JsonExecuteUpdateRecords => Set<JsonExecuteUpdateRecord>();

    public DbSet<PrimitiveCollectionRecord> PrimitiveCollectionRecords => Set<PrimitiveCollectionRecord>();

    public DbSet<GeneratedKeyRecord> GeneratedKeyRecords => Set<GeneratedKeyRecord>();

    public DbSet<DefaultValueRecord> DefaultValueRecords => Set<DefaultValueRecord>();

    public DbSet<AttributeConfiguredRecord> AttributeConfiguredRecords => Set<AttributeConfiguredRecord>();

    public DbSet<CommentedRecord> CommentedRecords => Set<CommentedRecord>();

    public DbSet<IndexSortRecord> IndexSortRecords => Set<IndexSortRecord>();

    [DbFunction(Name = "lower", IsBuiltIn = true, IsNullable = true)]
    public static string? Lower(string? value) => throw new NotSupportedException("This method is intended for use in EF Core queries.");

    [DbFunction("lower", "pg_catalog", IsBuiltIn = true, IsNullable = true)]
    public static string? LowerInSchema(string? value) => throw new NotSupportedException("This method is intended for use in EF Core queries.");

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        FeatureSchema.ConfigureConventions(configurationBuilder);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        FeatureSchema.Configure(modelBuilder);
        modelBuilder.SharedTypeEntity<Dictionary<string, object>>("EF10NamedPerson", entity =>
        {
            entity.ToTable("ef10conformance_namedpeople");
            entity.IndexerProperty<Guid>("Id").HasColumnName("id");
            entity.IndexerProperty<string>("Name").HasColumnName("name").HasMaxLength(160);
            entity.HasKey("Id");
        });

        modelBuilder.Entity<Person>(entity =>
        {
            entity.ToTable("ef10conformancepeople");
            entity.HasKey(person => person.Id);
            entity.Property(person => person.Id).HasColumnName("id");
            entity.Property(person => person.Name).HasColumnName("name").IsRequired().HasMaxLength(160);
            entity.Property(person => person.OptionalLabel).HasColumnName("optionallabel");
            entity.Property(person => person.Age).HasColumnName("age");
            entity.Property<string>("ShadowLabel").HasColumnName("shadowlabel");
            entity.Property(person => person.OptionalRank).HasColumnName("optionalrank");
            entity.Property(person => person.Version).HasColumnName("version").IsConcurrencyToken();
            entity.Property(person => person.IsDeleted).HasColumnName("isdeleted");
            entity.Property(person => person.IsArchived).HasColumnName("isarchived");
            entity.HasQueryFilter("SoftDelete", person => !person.IsDeleted);
            entity.HasQueryFilter("Archive", person => !person.IsArchived);
        });
        modelBuilder.Entity<UniqueValueRecord>(entity =>
        {
            entity.ToTable("ef10conformanceuniquevalues");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.Value).HasColumnName("value").IsRequired().HasMaxLength(160);
        });
        modelBuilder.Entity<CommentedRecord>(entity =>
        {
            entity.ToTable("ef10conformance_commentedrecord");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.Value).HasColumnName("value");
        });
        modelBuilder.Entity<IndexSortRecord>(entity =>
        {
            entity.ToTable("ef10conformance_indexsort");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.First).HasColumnName("first");
            entity.Property(record => record.Second).HasColumnName("second");
        });
        modelBuilder.Entity<FilteredUniqueValueRecord>(entity =>
        {
            entity.ToTable("ef10conformance_filtereduniquevalues");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.Value).HasColumnName("value").IsRequired().HasMaxLength(160);
            entity.Property(record => record.IsActive).HasColumnName("isactive");
            if (ProviderTestRuntime.Adapter.Capabilities.Supports("filtered-indexes"))
            {
                entity.HasIndex(record => record.Value).IsUnique().HasFilter("isactive = 1");
            }
        });
        modelBuilder.Entity<KeylessPersonRow>(entity =>
        {
            entity.ToTable("ef10conformancekeylesspeople");
            entity.Property(row => row.Id).HasColumnName("id");
            entity.Property(row => row.Name).HasColumnName("name");
            entity.Property(row => row.Age).HasColumnName("age");
        });
        modelBuilder.Entity<AttributedConfigurationRecord>();
        modelBuilder.Entity<PrecisionAttributeRecord>(entity =>
        {
            entity.ToTable("ef10conformanceprecisionattribute");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.Amount).HasColumnName("amount");
        });
        modelBuilder.Entity<RestrictPrincipal>(entity =>
        {
            entity.ToTable("ef10conformance_restrictprincipals");
            entity.HasKey(principal => principal.Id);
            entity.Property(principal => principal.Id).HasColumnName("id");
            entity.HasMany(principal => principal.Dependents)
                .WithOne(dependent => dependent.Principal)
                .HasForeignKey(dependent => dependent.PrincipalId)
                .IsRequired();
        });
        modelBuilder.Entity<RestrictDependent>(entity =>
        {
            entity.ToTable("ef10conformance_restrictdependents");
            entity.HasKey(dependent => dependent.Id);
            entity.Property(dependent => dependent.Id).HasColumnName("id");
            entity.Property(dependent => dependent.PrincipalId).HasColumnName("principalid");
        });
        modelBuilder.Entity<CascadePrincipal>(entity =>
        {
            entity.ToTable("ef10conformance_cascadeprincipals");
            entity.HasKey(principal => principal.Id);
            entity.Property(principal => principal.Id).HasColumnName("id");
            entity.HasMany(principal => principal.Dependents)
                .WithOne(dependent => dependent.Principal)
                .HasForeignKey(dependent => dependent.PrincipalId)
                .IsRequired();
        });
        modelBuilder.Entity<CascadeDependent>(entity =>
        {
            entity.ToTable("ef10conformance_cascadedependents");
            entity.HasKey(dependent => dependent.Id);
            entity.Property(dependent => dependent.Id).HasColumnName("id");
            entity.Property(dependent => dependent.PrincipalId).HasColumnName("principalid");
        });
        modelBuilder.Entity<SetNullPrincipal>(entity =>
        {
            entity.ToTable("ef10conformance_setnullprincipals");
            entity.HasKey(principal => principal.Id);
            entity.Property(principal => principal.Id).HasColumnName("id");
            entity.HasMany(principal => principal.Dependents)
                .WithOne(dependent => dependent.Principal)
                .HasForeignKey(dependent => dependent.PrincipalId)
                .IsRequired(false);
        });
        modelBuilder.Entity<SetNullDependent>(entity =>
        {
            entity.ToTable("ef10conformance_setnulldependents");
            entity.HasKey(dependent => dependent.Id);
            entity.Property(dependent => dependent.Id).HasColumnName("id");
            entity.Property(dependent => dependent.PrincipalId).HasColumnName("principalid");
        });
        modelBuilder.Entity<ClientCascadePrincipal>(entity =>
        {
            entity.ToTable("ef10conformance_clientcascadeprincipals");
            entity.HasKey(principal => principal.Id);
            entity.Property(principal => principal.Id).HasColumnName("id");
            entity.HasMany(principal => principal.Dependents).WithOne(dependent => dependent.Principal)
                .HasForeignKey(dependent => dependent.PrincipalId).IsRequired();
        });
        modelBuilder.Entity<ClientCascadeDependent>(entity =>
        {
            entity.ToTable("ef10conformance_clientcascadedependents");
            entity.HasKey(dependent => dependent.Id);
            entity.Property(dependent => dependent.Id).HasColumnName("id");
            entity.Property(dependent => dependent.PrincipalId).HasColumnName("principalid");
        });
        modelBuilder.Entity<ClientSetNullPrincipal>(entity =>
        {
            entity.ToTable("ef10conformance_clientsetnullprincipals");
            entity.HasKey(principal => principal.Id);
            entity.Property(principal => principal.Id).HasColumnName("id");
            entity.HasMany(principal => principal.Dependents)
                .WithOne(dependent => dependent.Principal)
                .HasForeignKey(dependent => dependent.PrincipalId)
                .IsRequired(false);
        });
        modelBuilder.Entity<ClientSetNullDependent>(entity =>
        {
            entity.ToTable("ef10conformance_clientsetnulldependents");
            entity.HasKey(dependent => dependent.Id);
            entity.Property(dependent => dependent.Id).HasColumnName("id");
            entity.Property(dependent => dependent.PrincipalId).HasColumnName("principalid");
        });
        modelBuilder.Entity<NoActionPrincipal>(entity =>
        {
            entity.ToTable("ef10conformance_noactionprincipals");
            entity.HasKey(principal => principal.Id);
            entity.Property(principal => principal.Id).HasColumnName("id");
            entity.HasMany(principal => principal.Dependents).WithOne(dependent => dependent.Principal)
                .HasForeignKey(dependent => dependent.PrincipalId).IsRequired();
        });
        modelBuilder.Entity<NoActionDependent>(entity =>
        {
            entity.ToTable("ef10conformance_noactiondependents");
            entity.HasKey(dependent => dependent.Id);
            entity.Property(dependent => dependent.Id).HasColumnName("id");
            entity.Property(dependent => dependent.PrincipalId).HasColumnName("principalid");
        });
        modelBuilder.Entity<ClientNoActionPrincipal>(entity =>
        {
            entity.ToTable("ef10conformance_clientnoactionprincipals");
            entity.HasKey(principal => principal.Id);
            entity.Property(principal => principal.Id).HasColumnName("id");
            entity.HasMany(principal => principal.Dependents).WithOne(dependent => dependent.Principal)
                .HasForeignKey(dependent => dependent.PrincipalId).IsRequired();
        });
        modelBuilder.Entity<ClientNoActionDependent>(entity =>
        {
            entity.ToTable("ef10conformance_clientnoactiondependents");
            entity.HasKey(dependent => dependent.Id);
            entity.Property(dependent => dependent.Id).HasColumnName("id");
            entity.Property(dependent => dependent.PrincipalId).HasColumnName("principalid");
        });
        modelBuilder.Entity<Blog>(entity =>
        {
            entity.ToTable("ef10conformanceblogs");
            entity.HasKey(blog => blog.Id);
            entity.Property(blog => blog.Id).HasColumnName("id");
            entity.Property(blog => blog.Name).HasColumnName("name").IsRequired().HasMaxLength(160);
            entity.HasMany(blog => blog.Posts).WithOne(post => post.Blog).HasForeignKey(post => post.BlogId);
        });
        modelBuilder.Entity<HierarchyNode>(entity =>
        {
            entity.ToTable("ef10conformancehierarchynodes");
            entity.HasKey(node => node.Id);
            entity.Property(node => node.Id).HasColumnName("id");
            entity.Property(node => node.Name).HasColumnName("name").IsRequired().HasMaxLength(160);
            entity.Property(node => node.ParentId).HasColumnName("parentid");
            entity.HasOne(node => node.Parent).WithMany(node => node.Children)
                .HasForeignKey(node => node.ParentId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Account>(entity =>
        {
            entity.ToTable("ef10conformanceaccounts");
            entity.HasKey(account => account.Id);
            entity.Property(account => account.Id).HasColumnName("id");
            entity.Property(account => account.Name).HasColumnName("name").IsRequired().HasMaxLength(160);
            entity.HasOne(account => account.Settings)
                .WithOne(settings => settings.Account)
                .HasForeignKey<AccountSettings>(settings => settings.AccountId)
                .IsRequired();
        });
        modelBuilder.Entity<AccountSettings>(entity =>
        {
            entity.ToTable("ef10conformanceaccountsettings");
            entity.HasKey(settings => settings.AccountId);
            entity.Property(settings => settings.AccountId).HasColumnName("accountid");
            entity.Property(settings => settings.Value).HasColumnName("value").IsRequired().HasMaxLength(160);
        });
        modelBuilder.Entity<Course>(entity =>
        {
            entity.ToTable("ef10conformancecourses");
            entity.HasKey(course => course.Id);
            entity.Property(course => course.Id).HasColumnName("id");
            entity.Property(course => course.Title).HasColumnName("title").IsRequired().HasMaxLength(160);
            entity.HasMany(course => course.Learners)
                .WithMany(learner => learner.Courses)
                .UsingEntity("ef10conformancecourselearners");
            entity.HasMany(course => course.AlternateLearners)
                .WithMany(learner => learner.AlternateCourses)
                .UsingEntity(typeof(Dictionary<string, object>));
            entity.HasMany(course => course.NamedLearners)
                .WithMany(learner => learner.NamedCourses)
                .UsingEntity("ef10conformancecoursenamedlearners", typeof(Dictionary<string, object>));
            entity.HasMany(course => course.ConfiguredLearners)
                .WithMany(learner => learner.ConfiguredCourses)
                .UsingEntity(join => join.ToTable("ef10conformancecourseconfiguredlearners"));
            entity.HasMany(course => course.TypedConfiguredLearners)
                .WithMany(learner => learner.TypedConfiguredCourses)
                .UsingEntity(typeof(Dictionary<string, object>), join => join.ToTable("ef10conformancecoursetypedconfiguredlearners"));
            entity.HasMany(course => course.NamedConfiguredLearners)
                .WithMany(learner => learner.NamedConfiguredCourses)
                .UsingEntity("ef10conformancecoursenamedconfiguredlearners", join => join.ToTable("ef10conformancecoursenamedconfiguredlearners"));
            entity.HasMany(course => course.NamedTypedConfiguredLearners)
                .WithMany(learner => learner.NamedTypedConfiguredCourses)
                .UsingEntity("ef10conformancecoursenamedtypedconfiguredlearners", typeof(Dictionary<string, object>), join => join.ToTable("ef10conformancecoursenamedtypedconfiguredlearners"));
            entity.HasMany(course => course.RelationshipConfiguredLearners)
                .WithMany(learner => learner.RelationshipConfiguredCourses)
                .UsingEntity(
                    right => right.HasOne(typeof(Learner)).WithMany().HasForeignKey("LearnerId"),
                    left => left.HasOne(typeof(Course)).WithMany().HasForeignKey("CourseId"));
            entity.HasMany(course => course.TypedRelationshipConfiguredLearners)
                .WithMany(learner => learner.TypedRelationshipConfiguredCourses)
                .UsingEntity(typeof(Dictionary<string, object>),
                    right => right.HasOne(typeof(Learner)).WithMany().HasForeignKey("LearnerId"),
                    left => left.HasOne(typeof(Course)).WithMany().HasForeignKey("CourseId"));
            entity.HasMany(course => course.NamedRelationshipConfiguredLearners)
                .WithMany(learner => learner.NamedRelationshipConfiguredCourses)
                .UsingEntity("ef10conformancecoursenamedrelationshipconfiguredlearners",
                    right => right.HasOne(typeof(Learner)).WithMany().HasForeignKey("LearnerId"),
                    left => left.HasOne(typeof(Course)).WithMany().HasForeignKey("CourseId"));
            entity.HasMany(course => course.NamedTypedRelationshipConfiguredLearners)
                .WithMany(learner => learner.NamedTypedRelationshipConfiguredCourses)
                .UsingEntity("ef10conformancecoursenamedtypedrelationshipconfiguredlearners", typeof(Dictionary<string, object>),
                    right => right.HasOne(typeof(Learner)).WithMany().HasForeignKey("LearnerId"),
                    left => left.HasOne(typeof(Course)).WithMany().HasForeignKey("CourseId"));
            entity.HasMany(course => course.FullyConfiguredLearners)
                .WithMany(learner => learner.FullyConfiguredCourses)
                .UsingEntity(
                    right => right.HasOne(typeof(Learner)).WithMany().HasForeignKey("LearnerId"),
                    left => left.HasOne(typeof(Course)).WithMany().HasForeignKey("CourseId"),
                    join => join.ToTable("ef10conformancecoursefullyconfiguredlearners"));
            entity.HasMany(course => course.TypedFullyConfiguredLearners)
                .WithMany(learner => learner.TypedFullyConfiguredCourses)
                .UsingEntity(typeof(Dictionary<string, object>),
                    right => right.HasOne(typeof(Learner)).WithMany().HasForeignKey("LearnerId"),
                    left => left.HasOne(typeof(Course)).WithMany().HasForeignKey("CourseId"),
                    join => join.ToTable("ef10conformancecoursetypedfullyconfiguredlearners"));
            entity.HasMany(course => course.NamedFullyConfiguredLearners)
                .WithMany(learner => learner.NamedFullyConfiguredCourses)
                .UsingEntity("ef10conformancecoursenamedfullyconfiguredlearners",
                    right => right.HasOne(typeof(Learner)).WithMany().HasForeignKey("LearnerId"),
                    left => left.HasOne(typeof(Course)).WithMany().HasForeignKey("CourseId"),
                    join => join.ToTable("ef10conformancecoursenamedfullyconfiguredlearners"));
            entity.HasMany(course => course.NamedTypedFullyConfiguredLearners)
                .WithMany(learner => learner.NamedTypedFullyConfiguredCourses)
                .UsingEntity("ef10conformancecoursenamedtypedfullyconfiguredlearners", typeof(Dictionary<string, object>),
                    right => right.HasOne(typeof(Learner)).WithMany().HasForeignKey("LearnerId"),
                    left => left.HasOne(typeof(Course)).WithMany().HasForeignKey("CourseId"),
                    join => join.ToTable("ef10conformancecoursenamedtypedfullyconfiguredlearners"));
        });
        modelBuilder.Entity<Learner>(entity =>
        {
            entity.ToTable("ef10conformancelearners");
            entity.HasKey(learner => learner.Id);
            entity.Property(learner => learner.Id).HasColumnName("id");
            entity.Property(learner => learner.Name).HasColumnName("name").IsRequired().HasMaxLength(160);
        });
        modelBuilder.Entity<Post>(entity =>
        {
            entity.ToTable("ef10conformanceposts");
            entity.HasKey(post => post.Id);
            entity.Property(post => post.Id).HasColumnName("id");
            entity.Property(post => post.BlogId).HasColumnName("blogid");
            entity.Property(post => post.Title).HasColumnName("title").IsRequired().HasMaxLength(160);
            entity.HasMany(post => post.Comments).WithOne(comment => comment.Post).HasForeignKey(comment => comment.PostId);
        });
        modelBuilder.Entity<Comment>(entity =>
        {
            entity.ToTable("ef10conformancecomments");
            entity.HasKey(comment => comment.Id);
            entity.Property(comment => comment.Id).HasColumnName("id");
            entity.Property(comment => comment.PostId).HasColumnName("postid");
            entity.Property(comment => comment.Text).HasColumnName("text").IsRequired().HasMaxLength(160);
        });
        modelBuilder.Entity<ScalarRecord>(entity =>
        {
            entity.ToTable("ef10conformancescalars");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.Amount).HasColumnName("amount").HasPrecision(18, 4);
            entity.Property(record => record.ConvertedAmount).HasColumnName("convertedamount").HasConversion<string>();
            entity.Property(typeof(decimal), nameof(ScalarRecord.TypeConverterAmount)).HasConversion(typeof(DecimalToStringConverter));
            entity.Property(typeof(decimal), nameof(ScalarRecord.InstanceConverterAmount)).HasConversion(new DecimalToStringConverter());
            entity.Property(typeof(decimal), nameof(ScalarRecord.ComparerConverterAmount)).HasConversion<DecimalToStringConverter>(new DecimalValueComparer());
            entity.Property(typeof(decimal), nameof(ScalarRecord.ProviderComparerConverterAmount)).HasConversion<DecimalToStringConverter>(new DecimalValueComparer(), new StringValueComparer());
            entity.Property(typeof(decimal), nameof(ScalarRecord.GenericComparerTypeAmount)).HasConversion<DecimalToStringConverter, DecimalValueComparer>();
            entity.Property(typeof(decimal), nameof(ScalarRecord.GenericProviderComparerTypeAmount)).HasConversion<DecimalToStringConverter, DecimalValueComparer, StringValueComparer>();
            entity.Property(typeof(decimal), nameof(ScalarRecord.RuntimeComparerTypesAmount)).HasConversion(typeof(DecimalToStringConverter), typeof(DecimalValueComparer));
            entity.Property(typeof(decimal), nameof(ScalarRecord.RuntimeProviderComparerTypesAmount)).HasConversion(typeof(DecimalToStringConverter), typeof(DecimalValueComparer), typeof(StringValueComparer));
            entity.Property(typeof(decimal), nameof(ScalarRecord.TypeComparerConverterAmount)).HasConversion(typeof(DecimalToStringConverter), new DecimalValueComparer());
            entity.Property(typeof(decimal), nameof(ScalarRecord.TypeProviderComparerConverterAmount)).HasConversion(typeof(DecimalToStringConverter), new DecimalValueComparer(), new StringValueComparer());
            entity.Property(typeof(decimal), nameof(ScalarRecord.InstanceComparerConverterAmount)).HasConversion(new DecimalToStringConverter(), new DecimalValueComparer());
            entity.Property(typeof(decimal), nameof(ScalarRecord.InstanceProviderComparerConverterAmount)).HasConversion(new DecimalToStringConverter(), new DecimalValueComparer(), new StringValueComparer());
            entity.Property(record => record.TypedComparerConverterAmount).HasConversion(new DecimalToStringConverter(), new DecimalValueComparer());
            entity.Property(record => record.TypedProviderComparerConverterAmount).HasConversion(new DecimalToStringConverter(), new DecimalValueComparer(), new StringValueComparer());
            entity.Property(record => record.TypedTypeComparerConverterAmount).HasConversion(typeof(DecimalToStringConverter), new DecimalValueComparer());
            entity.Property(record => record.TypedTypeProviderComparerConverterAmount).HasConversion(typeof(DecimalToStringConverter), new DecimalValueComparer(), new StringValueComparer());
            entity.Property(record => record.TypedInstanceConverterAmount).HasConversion(new DecimalToStringConverter());
            entity.Property(record => record.TypedGenericComparerAmount).HasConversion<DecimalToStringConverter>(new DecimalValueComparer());
            entity.Property(record => record.TypedGenericProviderComparerAmount).HasConversion<DecimalToStringConverter>(new DecimalValueComparer(), new StringValueComparer());
            entity.Property(record => record.TypedRuntimeComparerTypesAmount).HasConversion(typeof(DecimalToStringConverter), typeof(DecimalValueComparer));
            entity.Property(record => record.TypedRuntimeProviderComparerTypesAmount).HasConversion(typeof(DecimalToStringConverter), typeof(DecimalValueComparer), typeof(StringValueComparer));
            entity.Property(record => record.TypeConvertedAmount).HasConversion(typeof(string));
            entity.Property(record => record.ExpressionConvertedAmount).HasConversion<string>(value => value.ToString(), value => decimal.Parse(value));
            entity.Property(record => record.ConverterConvertedAmount).HasConversion(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<decimal, string>(value => value.ToString(), value => decimal.Parse(value)));
            entity.Property(typeof(decimal), nameof(ScalarRecord.NonGenericConvertedAmount)).HasConversion(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<decimal, string>(value => value.ToString(), value => decimal.Parse(value)));
            var decimalComparer = new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<decimal>((left, right) => left == right, value => value.GetHashCode(), value => value);
            var stringComparer = new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<string>((left, right) => left == right, value => value.GetHashCode(), value => value);
            entity.Property(record => record.ComparerConvertedAmount).HasConversion<string>(value => value.ToString(), value => decimal.Parse(value), decimalComparer);
            entity.Property(record => record.ProviderComparerConvertedAmount).HasConversion<string>(value => value.ToString(), value => decimal.Parse(value), decimalComparer, stringComparer);
            entity.Property(record => record.Day).HasColumnName("day");
            entity.Property(record => record.Start).HasColumnName("start").HasPrecision(6);
            entity.Property(record => record.Enabled).HasColumnName("enabled");
            entity.Property(record => record.Payload).HasColumnName("payload");
            entity.Property(record => record.Mood).HasColumnName("mood").HasConversion<string>();
        });
        modelBuilder.Entity<NullableScalarRecord>(entity =>
        {
            entity.ToTable("ef10conformancenullablescalars");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.Integer).HasColumnName("integer_value");
            entity.Property(record => record.Flag).HasColumnName("flag");
            entity.Property(record => record.Amount).HasColumnName("amount").HasPrecision(18, 4);
            entity.Property(record => record.Text).HasColumnName("text_value").HasMaxLength(160);
            entity.Property(record => record.Day).HasColumnName("day");
            entity.Property(record => record.Time).HasColumnName("time_value").HasPrecision(6);
            entity.Property(record => record.Payload).HasColumnName("payload");
            entity.Property(record => record.Token).HasColumnName("token");
            entity.Property(record => record.Duration).HasColumnName("duration");
            entity.Property(record => record.DateTimeValue).HasColumnName("datetime_value").HasPrecision(6);
            entity.Property(record => record.OffsetDateTimeValue).HasColumnName("offset_datetime_value").HasPrecision(6);
        });
        modelBuilder.Entity<TextFidelityRecord>(entity =>
        {
            entity.ToTable("ef10conformancelargetext");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.Text).HasColumnName("large_text").IsRequired();
        });
        modelBuilder.Entity<AdditionalClrTypesRecord>(entity =>
        {
            entity.ToTable("ef10conformanceadditionaltypes");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.ByteValue).HasColumnName("bytevalue");
            entity.Property(record => record.Int16Value).HasColumnName("int16value");
            entity.Property(record => record.Int64Value).HasColumnName("int64value");
            entity.Property(record => record.SingleValue).HasColumnName("singlevalue");
            entity.Property(record => record.DoubleValue).HasColumnName("doublevalue");
            entity.Property(record => record.CharacterValue).HasColumnName("charactervalue");
            entity.Property(record => record.DurationValue).HasColumnName("durationvalue");
        });
        modelBuilder.Entity<TemporalTypesRecord>(entity =>
        {
            entity.ToTable("ef10conformancetemporaltypes");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.DateTimeValue).HasColumnName("localdatetime").HasPrecision(6);
            entity.Property(record => record.UtcDateTime).HasColumnName("utcdatetime").HasPrecision(6);
            entity.Property(record => record.OffsetDateTime).HasColumnName("offsetdatetime").HasPrecision(6);
        });
        modelBuilder.Entity<TphItem>(entity =>
        {
            entity.ToTable("ef10conformancetph");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.Name).HasColumnName("name").IsRequired();
            entity.HasDiscriminator("kind", typeof(string))
                .HasValue<TphArticle>("article")
                .HasValue<TphVideo>("video");
        });
        modelBuilder.Entity<TphDefaultItem>(entity =>
        {
            entity.ToTable("ef10conformance_tphdefault");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.Name).HasColumnName("name");
            entity.HasDiscriminator();
        });
        modelBuilder.Entity<TptItem>(entity =>
        {
            entity.UseTptMappingStrategy();
            entity.ToTable("ef10conformancetptbase");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.Name).HasColumnName("name").IsRequired();
        });
        modelBuilder.Entity<TptArticle>().ToTable("ef10conformancetptarticle");
        modelBuilder.Entity<TptVideo>().ToTable("ef10conformancetptvideo");
        modelBuilder.Entity<TpcItem>(entity =>
        {
            entity.UseTpcMappingStrategy();
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.Name).HasColumnName("name").IsRequired();
        });
        modelBuilder.Entity<TpcArticle>().ToTable("ef10conformancetpcarticle");
        modelBuilder.Entity<TpcVideo>().ToTable("ef10conformancetpcvideo");
        modelBuilder.Entity<ComplexRecord>(entity =>
        {
            entity.ToTable("ef10conformancecomplex");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.ComplexProperty(nameof(ComplexRecord.Address), address =>
            {
                address.Property(typeof(string), nameof(AddressInfo.Street)).HasColumnName("address_street").IsRequired();
                address.Property(nameof(AddressInfo.City)).HasColumnName("address_city").IsRequired();
            });
            entity.ComplexProperty<AddressInfo>(nameof(ComplexRecord.ComparisonAddress), address =>
            {
                address.Property(nameof(AddressInfo.Street)).HasColumnName("comparison_address_street").IsRequired();
                address.Property(nameof(AddressInfo.City)).HasColumnName("comparison_address_city").IsRequired();
                var details = address.ComplexProperty<AddressDetails>(nameof(AddressInfo.Details), "ComparisonAddressDetails");
                details.Property(nameof(AddressDetails.Code)).HasColumnName("comparison_address_details_code");
                var shipping = address.ComplexProperty(typeof(AddressDetails), nameof(AddressInfo.ShippingDetails));
                shipping.Property(nameof(AddressDetails.Code)).HasColumnName("comparison_shipping_code");
            });
            entity.ComplexProperty(nameof(ComplexRecord.Address)).ComplexProperty(nameof(AddressInfo.Details))
                .Property(nameof(AddressDetails.Code)).HasColumnName("address_details_code");
            var addressShipping = entity.ComplexProperty(nameof(ComplexRecord.Address))
                .ComplexProperty<AddressDetails>(nameof(AddressInfo.ShippingDetails));
            addressShipping.Property<string>(nameof(AddressDetails.Code)).HasColumnName("address_shipping_code");
        });
        modelBuilder.Entity<OptionalComplexRecord>(entity =>
        {
            entity.ToTable("ef10conformanceoptionalcomplex");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.ComplexProperty(typeof(AddressInfo), nameof(OptionalComplexRecord.BillingAddress), "BillingAddressComplexType", address =>
            {
                address.Property(nameof(AddressInfo.Street)).HasColumnName("billing_street").IsRequired();
                address.Property(nameof(AddressInfo.City)).HasColumnName("billing_city");
                var shipping = address.ComplexProperty(typeof(AddressDetails), nameof(AddressInfo.ShippingDetails), "BillingShippingDetails");
                shipping.Property(nameof(AddressDetails.Code)).HasColumnName("billing_shipping_code");
            });
        });
        modelBuilder.Entity<StructComplexRecord>(entity =>
        {
            entity.ToTable("ef10conformancestructcomplex");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.ComplexProperty<AddressValue>(nameof(StructComplexRecord.Address), "StructAddress", address =>
            {
                address.Property(nameof(AddressValue.Street)).HasColumnName("street").IsRequired();
                address.Property(nameof(AddressValue.City)).HasColumnName("city").IsRequired();
            });
        });
        modelBuilder.Entity<OwnedAttributeRecord>(entity =>
        {
            entity.ToTable("ef10conformance_ownedattribute");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            var ownedValue = entity.OwnsOne(typeof(OwnedAttributeValue), nameof(OwnedAttributeRecord.Value));
            ownedValue.Property(nameof(OwnedAttributeValue.Label)).HasColumnName("label").IsRequired();
            ownedValue.Property(nameof(OwnedAttributeValue.Rank)).HasColumnName("rank");
            var ownedDetails = ownedValue.OwnsOne(typeof(OwnedAttributeDetails), nameof(OwnedAttributeValue.Details));
            ownedDetails.Property(nameof(OwnedAttributeDetails.Code)).HasColumnName("details_code").IsRequired();
            ownedDetails.ToTable("ef10conformance_ownedattribute_details");
            // Without JSON columns these three owned values fall back to columns of the owner's table.
            var supportsJson = ProviderTestRuntime.Adapter.Capabilities.Supports("json-mapping");
            var jsonOwned = entity.OwnsOne(record => record.JsonValue);
            if (supportsJson)
            {
                jsonOwned.ToJson("json_value");
            }

            jsonOwned.Property(value => value.Label);
            var genericJsonOwned = entity.OwnsOne(record => record.GenericJsonValue);
            if (supportsJson)
            {
                genericJsonOwned.ToJson();
            }

            var nonGenericNamedJsonOwned = entity.OwnsOne(typeof(OwnedAttributeValue), nameof(OwnedAttributeRecord.NamedJsonValue));
            if (supportsJson)
            {
                nonGenericNamedJsonOwned.ToJson("named_json_value");
            }

            var genericOwned = entity.OwnsOne(record => record.GenericValue);
            genericOwned.ToTable("ef10conformance_ownedattribute_generic");
            genericOwned.Property(value => value.Label).HasColumnName("label");
            var genericActionOwned = entity.OwnsOne(record => record.GenericActionValue);
            genericActionOwned.ToTable("ef10conformance_ownedattribute_genericaction", table => table.HasComment("Owned value table"));
            genericActionOwned.Property(value => value.Label).HasColumnName("label");
            var schemaOwned = entity.OwnsOne(record => record.SchemaValue);
            if (ProviderTestRuntime.Adapter.Capabilities.Supports("schemas"))
            {
                schemaOwned.ToTable("ef10conformance_ownedattribute_schema", "owned");
            }
            else
            {
                schemaOwned.ToTable("ef10conformance_ownedattribute_schema");
            }
            schemaOwned.Property(value => value.Label).HasColumnName("label");
            var schemaActionOwned = entity.OwnsOne(record => record.SchemaActionValue);
            if (ProviderTestRuntime.Adapter.Capabilities.Supports("schemas"))
            {
                schemaActionOwned.ToTable("ef10conformance_ownedattribute_schemaaction", "owned", table => table.HasComment("Owned value table"));
            }
            else
            {
                schemaActionOwned.ToTable("ef10conformance_ownedattribute_schemaaction", table => table.HasComment("Owned value table"));
            }
            schemaActionOwned.Property(value => value.Label).HasColumnName("label");
            var audit = ownedValue.OwnsOne("OwnedAuditDetails", nameof(OwnedAttributeValue.Audit));
            audit.Property(nameof(OwnedAttributeDetails.Code)).HasColumnName("audit_code");
            audit.ToTable(table => table.HasComment("Owned value table"));
            ownedValue.OwnsOne("OwnedReviewDetails", typeof(OwnedAttributeDetails), nameof(OwnedAttributeValue.Review))
                .Property(nameof(OwnedAttributeDetails.Code)).HasColumnName("review_code");
            ownedValue.OwnsOne("OwnedSettingsDetails", nameof(OwnedAttributeValue.Settings), details =>
                details.Property(nameof(OwnedAttributeDetails.Code)).HasColumnName("settings_code"));
            ownedValue.OwnsOne(typeof(OwnedAttributeDetails), nameof(OwnedAttributeValue.Notes), details =>
                details.Property(nameof(OwnedAttributeDetails.Code)).HasColumnName("notes_code"));
            ownedValue.OwnsOne("OwnedArchiveDetails", typeof(OwnedAttributeDetails), nameof(OwnedAttributeValue.Archive), details =>
                details.Property(nameof(OwnedAttributeDetails.Code)).HasColumnName("archive_code"));
            ownedValue.ToTable("ef10conformance_ownedattribute_values", table => table.HasComment("Owned value table"));
        });
        modelBuilder.Entity<BackingFieldRecord>(entity =>
        {
            entity.ToTable("ef10conformance_backingfield");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.Label).HasColumnName("label");
        });
        modelBuilder.Entity<NotifyingRecord>(entity =>
        {
            entity.ToTable("ef10conformance_notifyingrecords");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.Name).HasColumnName("name");
            entity.HasChangeTrackingStrategy(ChangeTrackingStrategy.ChangedNotifications);
        });
        modelBuilder.Entity<PropertyAccessRecord>(entity =>
        {
            entity.ToTable("ef10conformance_propertyaccess");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Ignore(record => record.SetterCalls);
            entity.Property(record => record.Field).HasColumnName("field").UsePropertyAccessMode(PropertyAccessMode.Field);
            entity.Property(record => record.FieldDuringConstruction).HasColumnName("fieldduringconstruction").UsePropertyAccessMode(PropertyAccessMode.FieldDuringConstruction);
            entity.Property(record => record.Property).HasColumnName("property").UsePropertyAccessMode(PropertyAccessMode.Property);
            entity.Property(record => record.PreferField).HasColumnName("preferfield").UsePropertyAccessMode(PropertyAccessMode.PreferField);
            entity.Property(record => record.PreferFieldDuringConstruction).HasColumnName("preferfieldduringconstruction").UsePropertyAccessMode(PropertyAccessMode.PreferFieldDuringConstruction);
            entity.Property(record => record.PreferProperty).HasColumnName("preferproperty").UsePropertyAccessMode(PropertyAccessMode.PreferProperty);
        });
        modelBuilder.Entity<SnapshotStrategyRecord>(entity =>
        {
            entity.ToTable("ef10conformance_snapshotstrategy");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.Name).HasColumnName("name");
            entity.HasChangeTrackingStrategy(ChangeTrackingStrategy.Snapshot);
        });
        modelBuilder.Entity<ChangingStrategyRecord>(entity =>
        {
            entity.ToTable("ef10conformance_changingstrategy");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.Name).HasColumnName("name");
            entity.HasChangeTrackingStrategy(ChangeTrackingStrategy.ChangingAndChangedNotifications);
        });
        modelBuilder.Entity<ChangingStrategyWithOriginalsRecord>(entity =>
        {
            entity.ToTable("ef10conformance_changingstrategyoriginals");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.Name).HasColumnName("name");
            entity.HasChangeTrackingStrategy(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues);
        });
        if (ProviderTestRuntime.Adapter.Capabilities.Supports("json-mapping"))
        {
            modelBuilder.Entity<JsonProfileRecord>(entity =>
            {
                entity.ToTable("ef10conformance_jsonprofiles");
                entity.HasKey(record => record.Id);
                entity.Property(record => record.Id).HasColumnName("id");
                entity.OwnsOne(record => record.Profile, profile =>
                {
                    profile.ToJson("profile");
                    profile.OwnsOne(value => value.Preferences);
                });
            });
            modelBuilder.Entity<JsonExecuteUpdateRecord>(entity =>
            {
                entity.ToTable("ef10conformance_jsonexecuteupdates");
                entity.HasKey(record => record.Id);
                entity.Property(record => record.Id).HasColumnName("id");
                entity.ComplexProperty(record => record.Details, details => details.ToJson("details"));
            });
        }
        else
        {
            modelBuilder.Ignore<JsonProfileRecord>();
            modelBuilder.Ignore<JsonExecuteUpdateRecord>();
        }
        modelBuilder.Entity<PrimitiveCollectionRecord>(entity =>
        {
            entity.ToTable("ef10conformanceprimitivecollections");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.Values).HasColumnName("values");
            entity.Property(record => record.OptionalValues).HasColumnName("optional_values");
            entity.Property(record => record.NullableValues).HasColumnName("nullable_values");
        });
        modelBuilder.Entity<GeneratedKeyRecord>(entity =>
        {
            entity.ToTable("ef10conformancegeneratedkeys");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(record => record.Name).HasColumnName("name").IsRequired().HasMaxLength(160);
        });
        modelBuilder.Entity<DefaultValueRecord>(entity =>
        {
            entity.ToTable("ef10conformancedefaultvalues");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).HasColumnName("id");
            entity.Property(record => record.RetryCount).HasColumnName("retry_count").HasDefaultValue(3);
            entity.Property(record => record.Enabled).HasColumnName("enabled").HasSentinel(false);
            entity.Property(nameof(DefaultValueRecord.Enabled)).HasDefaultValue((object)true);
            entity.Property(record => record.Label).HasColumnName("label").HasMaxLength(160).HasDefaultValue("database default");
        });
        modelBuilder.Entity<AttributeConfiguredRecord>();
    }

}

internal sealed class ConventionBuilderProbeContext : DbContext
{
    public ConventionBuilderProbeContext(DbContextOptions options) : base(options) { }
    public DbSet<ConventionBuilderProbe> Rows => Set<ConventionBuilderProbe>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<ConventionBuilderProbe>();
        entity.ToTable("ef10conformance_conventionprobe", "probe");
        entity.Property(row => row.Id);
        var label = entity.Property(row => row.Label);
        label.HasDefaultValue("label default");
        label.HasComment("Fluent label comment");
        var index = entity.HasIndex(row => row.Label);
        index.HasDatabaseName("ix_convention_label");
        index.HasFilter("label_name <> ''");
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Conventions.Add(_ => new ConventionBuilderProbeConvention());
}

/// <summary>
///     Uses the convention builders the way an application does, from a convention it registers. Each value it sets with lower
///     precedence must lose to the fluent one.
/// </summary>
internal sealed class ConventionBuilderProbeConvention : IModelFinalizingConvention
{
    // The runtime model drops comments and defaults, so the convention records what the public metadata reports.
    public static string? LabelComment { get; private set; }

    public static object? LabelDefault { get; private set; }

    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        var entity = modelBuilder.Metadata.FindEntityType(typeof(ConventionBuilderProbe))!;
        var label = entity.FindProperty(nameof(ConventionBuilderProbe.Label))!;
        label.Builder.HasComment("Convention label comment", fromDataAnnotation: true);
        label.Builder.HasDefaultValue("convention label default", fromDataAnnotation: true);
        label.Builder.HasColumnName("label_name", fromDataAnnotation: true);
        var storeObject = StoreObjectIdentifier.Table("ef10conformance_conventionprobe", "probe");
        label.Builder.HasColumnName("label_name", storeObject, fromDataAnnotation: true);
        entity.Builder.ToTable("ef10conformance_conventionprobe", "probe", fromDataAnnotation: true);
        var index = entity.GetIndexes().Single();
        index.Builder.HasDatabaseName("ix_convention_label", fromDataAnnotation: true);
        index.Builder.HasFilter("label_name IS NOT NULL", fromDataAnnotation: true);
        LabelComment = label.GetComment();
        LabelDefault = label.GetDefaultValue();
    }
}

internal sealed class ConventionBuilderProbe
{
    public int Id { get; set; }
    public string Label { get; set; } = string.Empty;
}

internal interface INativeTypeModelContext
{
    NativeTypeProbeDefinition Probe { get; }

    string TableSuffix { get; }
}

internal sealed class NativeTypeConformanceDbContext(
    DbContextOptions<NativeTypeConformanceDbContext> options,
    NativeTypeProbeDefinition probe,
    string tableSuffix) : DbContext(options), INativeTypeModelContext
{
    public NativeTypeProbeDefinition Probe { get; } = probe;

    public string TableSuffix { get; } = tableSuffix;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.SharedTypeEntity<Dictionary<string, object>>(Probe.EntityTypeName);
        entity.ToTable($"{Probe.TableName}_{TableSuffix}");
        entity.IndexerProperty<Guid>("id").HasColumnName("id");
        entity.HasKey("id");
        entity.IndexerProperty(Probe.Mapping.ClrType, "value")
            .HasColumnName("value")
            .HasColumnType(Probe.Mapping.StoreTypeName ?? Probe.Mapping.DatabaseTypeName);

        var nullableClrType = Probe.Mapping.ClrType.IsValueType && Nullable.GetUnderlyingType(Probe.Mapping.ClrType) is null
            ? typeof(Nullable<>).MakeGenericType(Probe.Mapping.ClrType)
            : Probe.Mapping.ClrType;
        var nullableEntity = modelBuilder.SharedTypeEntity<Dictionary<string, object>>(Probe.NullableEntityTypeName);
        nullableEntity.ToTable($"{Probe.NullableTableName}_{TableSuffix}");
        nullableEntity.IndexerProperty<Guid>("id").HasColumnName("id");
        nullableEntity.HasKey("id");
        nullableEntity.IndexerProperty(nullableClrType, "value")
            .HasColumnName("value")
            .HasColumnType(Probe.Mapping.StoreTypeName ?? Probe.Mapping.DatabaseTypeName)
            .IsRequired(false);
    }
}

internal sealed class NativeTypeTableLease(NativeTypeProbeDefinition probe, string tableSuffix) : IAsyncDisposable
{
    public NativeTypeConformanceDbContext CreateContext() => ProviderTestRuntime.CreateNativeTypeContext(probe, tableSuffix);

    public async ValueTask DisposeAsync()
    {
        await ProviderTestRuntime.CleanupNativeTypeTablesAsync(probe, tableSuffix, CancellationToken.None);
    }
}

/// <summary>Allows each discovered native type test to validate its own model without masking unrelated mappings.</summary>
internal sealed class ConformanceModelCacheKeyFactory : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime) => context is INativeTypeModelContext nativeContext
        ? (context.GetType(), nativeContext.Probe.Index, nativeContext.TableSuffix, designTime)
        : (context.GetType(), designTime);
}

internal sealed class Person
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? OptionalLabel { get; set; }

    public int Age { get; set; }

    public int? OptionalRank { get; set; }

    public int Version { get; set; }

    public bool IsDeleted { get; set; }

    public bool IsArchived { get; set; }
}

[Keyless]
internal sealed class KeylessPersonRow
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int Age { get; set; }
}

[EntityTypeConfiguration(typeof(AttributedConfigurationRecordConfiguration))]
internal sealed class AttributedConfigurationRecord
{
    public Guid Id { get; set; }

    public string Value { get; set; } = string.Empty;
}

internal sealed class AttributedConfigurationRecordConfiguration : IEntityTypeConfiguration<AttributedConfigurationRecord>
{
    public void Configure(EntityTypeBuilder<AttributedConfigurationRecord> builder)
    {
        builder.ToTable("ef10conformance_entityconfiguration");
        builder.HasKey(record => record.Id);
        builder.Property(record => record.Id).HasColumnName("id");
        builder.Property(record => record.Value).HasColumnName("value");
    }
}

[EntityTypeConfiguration<GenericAttributedConfigurationRecordConfiguration, GenericAttributedConfigurationRecord>]
internal sealed class GenericAttributedConfigurationRecord
{
    public Guid Id { get; set; }

    public string Value { get; set; } = string.Empty;
}

internal sealed class GenericAttributedConfigurationRecordConfiguration : IEntityTypeConfiguration<GenericAttributedConfigurationRecord>
{
    public void Configure(EntityTypeBuilder<GenericAttributedConfigurationRecord> builder)
    {
        builder.ToTable("ef10conformancegenericattributed");
        builder.HasKey(record => record.Id);
        builder.Property(record => record.Id).HasColumnName("configured_id");
        builder.Property(record => record.Value).HasColumnName("configured_value");
    }
}

internal sealed class Blog
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public ICollection<Post> Posts { get; set; } = new List<Post>();
}

internal sealed class HierarchyNode
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public Guid? ParentId { get; set; }

    public HierarchyNode? Parent { get; set; }

    public List<HierarchyNode> Children { get; set; } = [];
}

internal sealed class Account
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public AccountSettings? Settings { get; set; }
}

internal sealed class AccountSettings
{
    public Guid AccountId { get; set; }

    public string Value { get; set; } = string.Empty;

    public Account Account { get; set; } = null!;
}

internal sealed class Course
{
    public Guid Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public ICollection<Learner> Learners { get; set; } = new List<Learner>();

    public ICollection<Learner> AlternateLearners { get; set; } = new List<Learner>();

    public ICollection<Learner> NamedLearners { get; set; } = new List<Learner>();

    public ICollection<Learner> ConfiguredLearners { get; set; } = new List<Learner>();

    public ICollection<Learner> TypedConfiguredLearners { get; set; } = new List<Learner>();

    public ICollection<Learner> NamedConfiguredLearners { get; set; } = new List<Learner>();

    public ICollection<Learner> NamedTypedConfiguredLearners { get; set; } = new List<Learner>();

    public ICollection<Learner> RelationshipConfiguredLearners { get; set; } = new List<Learner>();

    public ICollection<Learner> TypedRelationshipConfiguredLearners { get; set; } = new List<Learner>();

    public ICollection<Learner> NamedRelationshipConfiguredLearners { get; set; } = new List<Learner>();

    public ICollection<Learner> NamedTypedRelationshipConfiguredLearners { get; set; } = new List<Learner>();

    public ICollection<Learner> FullyConfiguredLearners { get; set; } = new List<Learner>();

    public ICollection<Learner> TypedFullyConfiguredLearners { get; set; } = new List<Learner>();

    public ICollection<Learner> NamedFullyConfiguredLearners { get; set; } = new List<Learner>();

    public ICollection<Learner> NamedTypedFullyConfiguredLearners { get; set; } = new List<Learner>();
}

internal sealed class Learner
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public ICollection<Course> Courses { get; set; } = new List<Course>();

    public ICollection<Course> AlternateCourses { get; set; } = new List<Course>();

    public ICollection<Course> NamedCourses { get; set; } = new List<Course>();

    public ICollection<Course> ConfiguredCourses { get; set; } = new List<Course>();

    public ICollection<Course> TypedConfiguredCourses { get; set; } = new List<Course>();

    public ICollection<Course> NamedConfiguredCourses { get; set; } = new List<Course>();

    public ICollection<Course> NamedTypedConfiguredCourses { get; set; } = new List<Course>();

    public ICollection<Course> RelationshipConfiguredCourses { get; set; } = new List<Course>();

    public ICollection<Course> TypedRelationshipConfiguredCourses { get; set; } = new List<Course>();

    public ICollection<Course> NamedRelationshipConfiguredCourses { get; set; } = new List<Course>();

    public ICollection<Course> NamedTypedRelationshipConfiguredCourses { get; set; } = new List<Course>();

    public ICollection<Course> FullyConfiguredCourses { get; set; } = new List<Course>();

    public ICollection<Course> TypedFullyConfiguredCourses { get; set; } = new List<Course>();

    public ICollection<Course> NamedFullyConfiguredCourses { get; set; } = new List<Course>();

    public ICollection<Course> NamedTypedFullyConfiguredCourses { get; set; } = new List<Course>();
}

internal sealed class Post
{
    public Guid Id { get; set; }

    public Guid BlogId { get; set; }

    public string Title { get; set; } = string.Empty;

    public Blog? Blog { get; set; }

    public ICollection<Comment> Comments { get; set; } = new List<Comment>();
}

internal sealed class Comment
{
    public Guid Id { get; set; }

    public Guid PostId { get; set; }

    public string Text { get; set; } = string.Empty;

    public Post? Post { get; set; }
}

[Index(nameof(Value), IsUnique = true, Name = "IX_EF10_UniqueValueRecord_Value")]
internal sealed class UniqueValueRecord
{
    public Guid Id { get; set; }

    public string Value { get; set; } = string.Empty;
}

[Index(nameof(First), nameof(Second), Name = "IX_EF10_IndexSort_Mixed", IsDescending = new bool[] { true, false })]
[Index(nameof(First), nameof(Second), Name = "IX_EF10_IndexSort_AllDescending", AllDescending = true)]
internal sealed class IndexSortRecord
{
    public Guid Id { get; set; }

    public string First { get; set; } = string.Empty;

    public string Second { get; set; } = string.Empty;
}

[Comment("EF10 conformance table comment")]
internal sealed class CommentedRecord
{
    public Guid Id { get; set; }

    [Comment("EF10 conformance column comment")]
    public string Value { get; set; } = string.Empty;
}

internal sealed class FilteredUniqueValueRecord
{
    public Guid Id { get; set; }

    public string Value { get; set; } = string.Empty;

    public int IsActive { get; set; }
}

internal sealed class PrecisionAttributeRecord
{
    public Guid Id { get; set; }

    [Precision(18, 4)]
    public decimal Amount { get; set; }

}

internal sealed class RestrictPrincipal
{
    public Guid Id { get; set; }

    public ICollection<RestrictDependent> Dependents { get; set; } = new List<RestrictDependent>();
}

internal sealed class RestrictDependent
{
    public Guid Id { get; set; }

    public Guid PrincipalId { get; set; }

    [DeleteBehavior(DeleteBehavior.Restrict)]
    public RestrictPrincipal? Principal { get; set; }
}

internal sealed class CascadePrincipal
{
    public Guid Id { get; set; }

    public ICollection<CascadeDependent> Dependents { get; set; } = new List<CascadeDependent>();
}

internal sealed class CascadeDependent
{
    public Guid Id { get; set; }

    public Guid PrincipalId { get; set; }

    [DeleteBehavior(DeleteBehavior.Cascade)]
    public CascadePrincipal? Principal { get; set; }
}

internal sealed class SetNullPrincipal
{
    public Guid Id { get; set; }

    public ICollection<SetNullDependent> Dependents { get; set; } = new List<SetNullDependent>();
}

internal sealed class SetNullDependent
{
    public Guid Id { get; set; }

    public Guid? PrincipalId { get; set; }

    [DeleteBehavior(DeleteBehavior.SetNull)]
    public SetNullPrincipal? Principal { get; set; }
}

internal sealed class ClientCascadePrincipal
{
    public Guid Id { get; set; }

    public ICollection<ClientCascadeDependent> Dependents { get; set; } = new List<ClientCascadeDependent>();
}

internal sealed class ClientCascadeDependent
{
    public Guid Id { get; set; }

    public Guid PrincipalId { get; set; }

    [DeleteBehavior(DeleteBehavior.ClientCascade)]
    public ClientCascadePrincipal? Principal { get; set; }
}

internal sealed class ClientSetNullPrincipal
{
    public Guid Id { get; set; }

    public ICollection<ClientSetNullDependent> Dependents { get; set; } = new List<ClientSetNullDependent>();
}

internal sealed class ClientSetNullDependent
{
    public Guid Id { get; set; }

    public Guid? PrincipalId { get; set; }

    [DeleteBehavior(DeleteBehavior.ClientSetNull)]
    public ClientSetNullPrincipal? Principal { get; set; }
}

internal sealed class NoActionPrincipal
{
    public Guid Id { get; set; }

    public ICollection<NoActionDependent> Dependents { get; set; } = new List<NoActionDependent>();
}

internal sealed class NoActionDependent
{
    public Guid Id { get; set; }

    public Guid PrincipalId { get; set; }

    [DeleteBehavior(DeleteBehavior.NoAction)]
    public NoActionPrincipal? Principal { get; set; }
}

internal sealed class ClientNoActionPrincipal
{
    public Guid Id { get; set; }

    public ICollection<ClientNoActionDependent> Dependents { get; set; } = new List<ClientNoActionDependent>();
}

internal sealed class ClientNoActionDependent
{
    public Guid Id { get; set; }

    public Guid PrincipalId { get; set; }

    [DeleteBehavior(DeleteBehavior.ClientNoAction)]
    public ClientNoActionPrincipal? Principal { get; set; }
}

[System.ComponentModel.DataAnnotations.Schema.Table("ef10conformance_attributeconfigured")]
[PrimaryKey(nameof(Key))]
internal sealed class AttributeConfiguredRecord
{
    [System.ComponentModel.DataAnnotations.Schema.Column("recordkey")]
    public Guid Key { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("displayname")]
    [Unicode(false)]
    public string DisplayName { get; set; } = string.Empty;
}

internal sealed class ScalarRecord
{
    public Guid Id { get; set; }

    public decimal Amount { get; set; }

    public decimal ConvertedAmount { get; set; }

    public decimal TypeConverterAmount { get; set; }

    public decimal InstanceConverterAmount { get; set; }

    public decimal ComparerConverterAmount { get; set; }

    public decimal ProviderComparerConverterAmount { get; set; }

    public decimal TypeComparerConverterAmount { get; set; }

    public decimal TypeProviderComparerConverterAmount { get; set; }

    public decimal InstanceComparerConverterAmount { get; set; }

    public decimal InstanceProviderComparerConverterAmount { get; set; }

    public decimal TypedComparerConverterAmount { get; set; }

    public decimal TypedProviderComparerConverterAmount { get; set; }

    public decimal TypedTypeComparerConverterAmount { get; set; }

    public decimal TypedTypeProviderComparerConverterAmount { get; set; }

    public decimal GenericComparerTypeAmount { get; set; }

    public decimal GenericProviderComparerTypeAmount { get; set; }

    public decimal RuntimeComparerTypesAmount { get; set; }

    public decimal RuntimeProviderComparerTypesAmount { get; set; }

    public decimal TypedInstanceConverterAmount { get; set; }

    public decimal TypedGenericComparerAmount { get; set; }

    public decimal TypedGenericProviderComparerAmount { get; set; }

    public decimal TypedRuntimeComparerTypesAmount { get; set; }

    public decimal TypedRuntimeProviderComparerTypesAmount { get; set; }

    public decimal TypeConvertedAmount { get; set; }

    public decimal ExpressionConvertedAmount { get; set; }

    public decimal ConverterConvertedAmount { get; set; }

    public decimal NonGenericConvertedAmount { get; set; }

    public decimal ComparerConvertedAmount { get; set; }

    public decimal ProviderComparerConvertedAmount { get; set; }

    public DateOnly Day { get; set; }

    public TimeOnly Start { get; set; }

    public bool Enabled { get; set; }

    public byte[] Payload { get; set; } = [];

    public TestMood Mood { get; set; }
}

internal sealed class DecimalToStringConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<decimal, string>
{
    public DecimalToStringConverter()
        : base(value => value.ToString(), value => decimal.Parse(value))
    {
    }
}

internal sealed class DecimalValueComparer : Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<decimal>
{
    public DecimalValueComparer()
        : base((left, right) => left == right, value => value.GetHashCode(), value => value)
    {
    }
}

internal sealed class StringValueComparer : Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<string>
{
    public StringValueComparer()
        : base((left, right) => left == right, value => value.GetHashCode(), value => value)
    {
    }
}

internal sealed class NullableScalarRecord
{
    public Guid Id { get; set; }

    public int? Integer { get; set; }

    public bool? Flag { get; set; }

    public decimal? Amount { get; set; }

    public string? Text { get; set; }

    public DateOnly? Day { get; set; }

    public TimeOnly? Time { get; set; }

    public byte[]? Payload { get; set; }

    public Guid? Token { get; set; }

    public TimeSpan? Duration { get; set; }

    public DateTime? DateTimeValue { get; set; }

    public DateTimeOffset? OffsetDateTimeValue { get; set; }
}

internal sealed class TextFidelityRecord
{
    public Guid Id { get; set; }

    public string Text { get; set; } = string.Empty;
}

internal sealed class AdditionalClrTypesRecord
{
    public Guid Id { get; set; }

    public byte ByteValue { get; set; }

    public short Int16Value { get; set; }

    public long Int64Value { get; set; }

    public float SingleValue { get; set; }

    public double DoubleValue { get; set; }

    public char CharacterValue { get; set; }

    public TimeSpan DurationValue { get; set; }
}

internal sealed class TemporalTypesRecord
{
    public Guid Id { get; set; }

    public DateTime DateTimeValue { get; set; }

    public DateTime UtcDateTime { get; set; }

    public DateTimeOffset OffsetDateTime { get; set; }
}

internal enum TestMood
{
    Calm,
    Curious
}

internal abstract class TphItem
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;
}

internal sealed class TphDefaultItem
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

internal sealed class TphArticle : TphItem
{
    public string Body { get; set; } = string.Empty;
}

internal sealed class TphVideo : TphItem
{
    public int DurationSeconds { get; set; }
}

internal abstract class TptItem
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;
}

internal sealed class TptArticle : TptItem
{
    public string Body { get; set; } = string.Empty;
}

internal sealed class TptVideo : TptItem
{
    public int DurationSeconds { get; set; }
}

internal abstract class TpcItem
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;
}

internal sealed class TpcArticle : TpcItem
{
    public string Body { get; set; } = string.Empty;
}

internal sealed class TpcVideo : TpcItem
{
    public int DurationSeconds { get; set; }
}

internal sealed class ComplexRecord
{
    public Guid Id { get; set; }

    public AddressInfo Address { get; set; } = new();

    public AddressInfo ComparisonAddress { get; set; } = new();
}

internal sealed class OptionalComplexRecord
{
    public Guid Id { get; set; }

    public AddressInfo? BillingAddress { get; set; }
}

internal sealed class StructComplexRecord
{
    public Guid Id { get; set; }

    public AddressValue Address { get; set; }
}

internal struct AddressValue
{
    public required string Street { get; set; }

    public required string City { get; set; }
}

internal sealed class JsonProfileRecord
{
    public Guid Id { get; set; }

    public JsonProfile Profile { get; set; } = new();
}

internal sealed class JsonProfile
{
    public string Biography { get; set; } = string.Empty;

    public JsonPreferences Preferences { get; set; } = new();
}

internal sealed class JsonPreferences
{
    public bool EmailNotifications { get; set; }
}

internal sealed class JsonExecuteUpdateRecord
{
    public Guid Id { get; set; }

    public JsonExecuteUpdateDetails Details { get; set; } = new();
}

internal sealed class JsonExecuteUpdateDetails
{
    public string Title { get; set; } = string.Empty;

    public int Views { get; set; }
}

internal sealed class OwnedAttributeRecord
{
    public Guid Id { get; set; }

    public OwnedAttributeValue Value { get; set; } = new();
    public OwnedAttributeValue JsonValue { get; set; } = new();
    public OwnedAttributeValue GenericValue { get; set; } = new();
    public OwnedAttributeValue GenericActionValue { get; set; } = new();
    public OwnedAttributeValue SchemaValue { get; set; } = new();
    public OwnedAttributeValue SchemaActionValue { get; set; } = new();
    public OwnedAttributeValue NamedJsonValue { get; set; } = new();
    public OwnedAttributeValue GenericJsonValue { get; set; } = new();
}

internal sealed class OwnedAttributeValue
{
    public string Label { get; set; } = string.Empty;

    public int Rank { get; set; }

    public OwnedAttributeDetails Details { get; set; } = new();

    public OwnedAttributeDetails Audit { get; set; } = new();

    public OwnedAttributeDetails Review { get; set; } = new();

    public OwnedAttributeDetails Settings { get; set; } = new();

    public OwnedAttributeDetails Notes { get; set; } = new();

    public OwnedAttributeDetails Archive { get; set; } = new();
}

[Owned]
internal sealed class OwnedAttributeDetails
{
    public string Code { get; set; } = string.Empty;
}

internal sealed class BackingFieldRecord
{
    private string _label = string.Empty;

    public Guid Id { get; set; }

    [BackingField(nameof(_label))]
    public string Label => _label;

    public void ChangeLabel(string value) => _label = value;
}

internal sealed class NotifyingRecord : INotifyPropertyChanged
{
    private string _name = string.Empty;

    public Guid Id { get; set; }

    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
            {
                return;
            }

            _name = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

internal sealed class PropertyAccessRecord
{
    private string _field = string.Empty;
    private string _fieldDuringConstruction = string.Empty;
    private string _property = string.Empty;
    private string _preferField = string.Empty;
    private string _preferFieldDuringConstruction = string.Empty;
    private string _preferProperty = string.Empty;

    public Guid Id { get; set; }

    public int SetterCalls { get; private set; }

    public string Field { get => _field; set { _field = value; SetterCalls++; } }

    public string FieldDuringConstruction { get => _fieldDuringConstruction; set { _fieldDuringConstruction = value; SetterCalls++; } }

    public string Property { get => _property; set { _property = value; SetterCalls++; } }

    public string PreferField { get => _preferField; set { _preferField = value; SetterCalls++; } }

    public string PreferFieldDuringConstruction { get => _preferFieldDuringConstruction; set { _preferFieldDuringConstruction = value; SetterCalls++; } }

    public string PreferProperty { get => _preferProperty; set { _preferProperty = value; SetterCalls++; } }

    public void ResetSetterCalls() => SetterCalls = 0;
}

internal sealed class SnapshotStrategyRecord
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;
}

internal sealed class ChangingStrategyRecord : INotifyPropertyChanging, INotifyPropertyChanged
{
    private string _name = string.Empty;

    public Guid Id { get; set; }

    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
            {
                return;
            }

            PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(nameof(Name)));
            _name = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        }
    }

    public event PropertyChangingEventHandler? PropertyChanging;

    public event PropertyChangedEventHandler? PropertyChanged;
}

internal sealed class ChangingStrategyWithOriginalsRecord : INotifyPropertyChanging, INotifyPropertyChanged
{
    private string _name = string.Empty;

    public Guid Id { get; set; }

    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
            {
                return;
            }

            PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(nameof(Name)));
            _name = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        }
    }

    public event PropertyChangingEventHandler? PropertyChanging;

    public event PropertyChangedEventHandler? PropertyChanged;
}

internal sealed class AddressInfo
{
    public string Street { get; set; } = string.Empty;

    public string City { get; set; } = string.Empty;

    public AddressDetails Details { get; set; } = new();

    public AddressDetails ShippingDetails { get; set; } = new();
}

internal sealed class AddressDetails
{
    public string Code { get; set; } = string.Empty;
}

internal sealed class PrimitiveCollectionRecord
{
    public Guid Id { get; set; }

    public List<int> Values { get; set; } = [];

    public List<int?> OptionalValues { get; set; } = [];

    public List<int>? NullableValues { get; set; }
}

internal sealed class GeneratedKeyRecord
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;
}

internal sealed class DefaultValueRecord
{
    public Guid Id { get; set; }

    public int RetryCount { get; set; }

    public bool Enabled { get; set; }

    public string Label { get; set; } = null!;
}

internal sealed record NativeTypeProbeDefinition(
    int Index,
    NativeTypeMapping Mapping,
    string EntityTypeName,
    string TableName,
    string NullableEntityTypeName,
    string NullableTableName);

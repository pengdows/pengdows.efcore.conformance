using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace pengdows.efcore.conformance;

/// <summary>Configuration and database lifecycle boundary for a black-box provider run.</summary>
public interface IProviderAdapter
{
    string Name { get; }

    string Version { get; }

    void Configure(DbContextOptionsBuilder options, string connectionString);

    Task InitializeDatabaseAsync(DbContext context, CancellationToken cancellationToken);

    Task CleanupDatabaseAsync(DbContext context, CancellationToken cancellationToken);

    ProviderCapabilities Capabilities { get; }
}

/// <summary>Allows a provider adapter to set a relational command batch limit for conformance probes.</summary>
public interface IBatchSizeTestAdapter : IProviderAdapter
{
    void ConfigureBatchSize(DbContextOptionsBuilder options, string connectionString, int maximumBatchSize);
}

/// <summary>Registers provider design-time services for a black-box reverse-engineering probe.</summary>
public interface IReverseEngineeringServicesAdapter : IProviderAdapter
{
    void ConfigureReverseEngineeringServices(IServiceCollection services);
}

/// <summary>Optional public ADO.NET connection access used only for database type discovery.</summary>
public interface IAdoNetProviderAdapter : IProviderAdapter
{
    DbConnection CreateConnection(string connectionString);
}

/// <summary>Configures an EF context to use a caller-created ADO.NET connection.</summary>
public interface IExternalConnectionAdapter : IProviderAdapter
{
    void Configure(DbContextOptionsBuilder options, DbConnection connection);
}

/// <summary>Declares native column types the provider claims to map from the specified CLR types.</summary>
public interface INativeTypeMappingProfile : IProviderAdapter
{
    IReadOnlyList<NativeTypeMapping> NativeTypeMappings { get; }
}

/// <summary>Removes isolated native-type test tables after black-box persistence scenarios finish.</summary>
public interface INativeTypeTableCleanupAdapter : IProviderAdapter
{
    Task CleanupNativeTypeTablesAsync(
        string connectionString,
        IReadOnlyList<string> tableNames,
        CancellationToken cancellationToken);
}

/// <summary>A provider-claimed native store type and CLR mapping; it cannot customize samples or assertions.</summary>
public sealed record NativeTypeMapping(
    string DatabaseTypeName,
    Type ClrType,
    string? StoreTypeName = null,
    string? ProviderTypeId = null);

/// <summary>Optional provider configuration for relational query collection parameter modes.</summary>
public interface IParameterizedCollectionModeAdapter : IProviderAdapter
{
    void ConfigureParameterizedCollectionMode(
        DbContextOptionsBuilder options,
        string connectionString,
        ParameterTranslationMode mode);
}

/// <summary>Applies provider-native DuckDB STRUCT mapping to an EF complex property.</summary>
public interface IStructMappingTestAdapter : IProviderAdapter
{
    void ConfigureStructMapping(Microsoft.EntityFrameworkCore.Metadata.Builders.ComplexPropertyBuilder builder);
    void ConfigureStructFieldName(Microsoft.EntityFrameworkCore.Metadata.Builders.ComplexTypePropertyBuilder<string> propertyBuilder);
    void ConfigureNestedStructFieldName(Microsoft.EntityFrameworkCore.Metadata.Builders.ComplexPropertyBuilder propertyBuilder);
    void ConfigureAutoIncrement(Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<int> propertyBuilder);
    void ConfigureScalarStructField<TProperty>(
        Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> propertyBuilder,
        string structColumnName,
        string? fieldName,
        params string[] nestedFieldNames);
}

/// <summary>Configures a primitive property to use a provider-native DuckDB LIST column.</summary>
public interface IDuckDbListMappingTestAdapter : IProviderAdapter
{
    void ConfigureListMapping(Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder propertyBuilder);
}

/// <summary>Names a database collation used by shared case-insensitive query scenarios.</summary>
public interface ICollationTestAdapter : IProviderAdapter
{
    string CaseInsensitiveCollation { get; }
}

/// <summary>Reads index column order from public database catalog metadata.</summary>
public interface IIndexMetadataAdapter : IProviderAdapter
{
    IReadOnlyList<IndexColumnMetadata> GetIndexColumns(DbConnection openConnection, string tableName, string indexName);
}

/// <summary>Reads persisted comments from public database catalog metadata.</summary>
public interface ISchemaCommentMetadataAdapter : IProviderAdapter
{
    string? GetTableComment(DbConnection openConnection, string tableName);

    string? GetColumnComment(DbConnection openConnection, string tableName, string columnName);
}

public sealed record IndexColumnMetadata(string ColumnName, int Ordinal, bool IsDescending);

/// <summary>Optional database-catalog discovery for types omitted from ADO.NET schema metadata.</summary>
public interface ISupplementalTypeDiscovery
{
    IReadOnlyList<DatabaseTypeDefinition> DiscoverSupplementalTypes(DbConnection openConnection);
}

/// <summary>Inventories native database types independently through public database catalog metadata.</summary>
public interface IDatabaseTypeCatalogDiscovery : IProviderAdapter
{
    DatabaseTypeCatalogSnapshot DiscoverDatabaseTypeCatalog(DbConnection openConnection);
}

/// <summary>Declares applicability only; it cannot alter test expectations or assertions.</summary>
public sealed record ProviderCapabilities(
    IReadOnlySet<string> SupportedFeatures,
    IReadOnlySet<string> UnsupportedFeatures)
{
    public static IReadOnlySet<string> KnownFeatures { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "relational",
        "transactions",
        "isolation-serializable",
        "ambient-transactions",
        "savepoints",
        "migrations",
        "filtered-indexes",
        "json-mapping",
        "raw-sql",
        "execute-update",
        "execute-delete",
        "primitive-collections",
        "external-connection",
        "parameterized-collection-modes",
        "least-greatest-functions",
        "foreign-key-cascade",
        "migration-rename-index",
        "migration-check-constraint",
        "index-schema-metadata",
        "schema-comments",
        "migration-add-constraint-operations",
        "case-insensitive-collation",
        "migration-set-default",
        "index-sort-metadata",
        "sequences",
        "schemas",
        "database-collation-migration",
        "schema-qualified-functions",
        "native-type-fidelity",
        "idempotent-migration-scripts",
        "datetimeoffset-offset-roundtrip",
        "stored-computed-columns"
    };

    public IReadOnlyList<string> UndeclaredFeatures => KnownFeatures
        .Except(SupportedFeatures, StringComparer.Ordinal)
        .Except(UnsupportedFeatures, StringComparer.Ordinal)
        .Order(StringComparer.Ordinal)
        .ToArray();

    public bool Supports(string feature) => SupportedFeatures.Contains(feature);

    public bool IsDeclared(string feature) => SupportedFeatures.Contains(feature) || UnsupportedFeatures.Contains(feature);

    public void Validate()
    {
        var conflicts = SupportedFeatures.Intersect(UnsupportedFeatures, StringComparer.Ordinal).ToArray();
        if (conflicts.Length > 0)
        {
            throw new InvalidOperationException($"Capabilities cannot be both supported and unsupported: {string.Join(", ", conflicts)}.");
        }

        var unknown = SupportedFeatures.Concat(UnsupportedFeatures).Except(KnownFeatures, StringComparer.Ordinal).Distinct(StringComparer.Ordinal).ToArray();
        if (unknown.Length > 0)
        {
            throw new InvalidOperationException($"Provider declared unknown capabilities: {string.Join(", ", unknown)}.");
        }
    }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class CapabilityRequirementAttribute(string feature) : Attribute
{
    public string Feature { get; } = feature;
}

public enum ConformanceOutcome
{
    Pass,
    Fail,
    Untranslatable,
    Unsupported,
    UndeclaredCapability,
    Error,
    Skip,
    Inconclusive
}

public enum ConformanceSeverity
{
    Hard,
    Soft
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class ConformanceSeverityAttribute(ConformanceSeverity severity) : Attribute
{
    public ConformanceSeverity Severity { get; } = severity;
}

public sealed class ConformanceInfrastructureException(string message, Exception innerException)
    : Exception(message, innerException);

public sealed class UndeclaredCapabilityException(string feature)
    : Exception($"Provider capability '{feature}' was not declared.")
{
    public string Feature { get; } = feature;
}

[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class NativeTypeCoverageAttribute(
    string databaseTypeName,
    Type clrType,
    string behavioralContractId,
    string? providerName = null) : Attribute
{
    public string DatabaseTypeName { get; } = databaseTypeName;

    public Type ClrType { get; } = clrType;

    public string BehavioralContractId { get; } = behavioralContractId;

    /// <summary>Optional provider display name when the native type spelling is provider-specific.</summary>
    public string? ProviderName { get; } = providerName;
}

public sealed record NativeTypeCoverageResult(
    string DatabaseTypeName,
    string Outcome,
    IReadOnlyList<string> ClrTypes,
    IReadOnlyList<string> BehavioralContractIds)
{
    public string? ClrTypeName { get; init; }

    public string? ProviderTypeId { get; init; }

    public string? CreateFormat { get; init; }
}

public sealed record ConformanceResult(
    string ContractId,
    string DisplayName,
    ConformanceOutcome Outcome,
    string? Reason = null,
    string? ExceptionType = null,
    ConformanceSeverity Severity = ConformanceSeverity.Hard)
{
    /// <summary>Elapsed time inside the test method, excluding test setup and teardown.</summary>
    public double? TestMethodExecutionMilliseconds { get; init; }
}

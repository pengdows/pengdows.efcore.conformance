using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using pengdows.efcore.adonet.sqlite;
using pengdows.efcore.conformance;

namespace pengdows.efcore.conformance.Adapter.PengdowsSqlite;

/// <summary>Sample adapter for exercising the suite against the pengdows ADO.NET SQLite provider.</summary>
public sealed class PengdowsSqliteAdapter : IAdoNetProviderAdapter, IExternalConnectionAdapter, ISupplementalTypeDiscovery, IParameterizedCollectionModeAdapter, ICollationTestAdapter, IIndexMetadataAdapter, IBatchSizeTestAdapter, IReverseEngineeringServicesAdapter
{
    private static readonly ProviderCapabilities SupportedCapabilities = new(
        new HashSet<string>(StringComparer.Ordinal)
        {
            "stored-computed-columns",
            "relational", "foreign-key-cascade",
            "transactions", "isolation-serializable", "datetimeoffset-offset-roundtrip",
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
            "case-insensitive-collation",
            "migration-set-default",
            "index-sort-metadata"
        },
        new HashSet<string>(StringComparer.Ordinal)
        {
            "ambient-transactions",
            "migration-rename-index",
            "migration-check-constraint",
            "index-schema-metadata",
            "schema-comments",
            "migration-add-constraint-operations",
            "sequences",
            "schemas",
            "database-collation-migration",
            "schema-qualified-functions",
            "native-type-fidelity",
            "least-greatest-functions",
            "idempotent-migration-scripts"
        });

    public string Name => "pengdows.efcore.adonet SQLite";

    public string CaseInsensitiveCollation => "NOCASE";

    public string Version => typeof(pengdows.efcore.adonet.sqlite.SqliteDbContextOptionsBuilderExtensions).Assembly.GetName().Version?.ToString() ?? "unknown";

    public ProviderCapabilities Capabilities => SupportedCapabilities;

    public void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options.UseAdoNetSqlite(connectionString);

    public void ConfigureBatchSize(DbContextOptionsBuilder options, string connectionString, int maximumBatchSize) =>
        options.UseAdoNetSqlite(connectionString, adoNet => adoNet.MaxBatchSize(maximumBatchSize));

    public void ConfigureReverseEngineeringServices(IServiceCollection services) =>
        new SqliteDesignTimeServices().ConfigureDesignTimeServices(services);

    public void ConfigureParameterizedCollectionMode(
        DbContextOptionsBuilder options,
        string connectionString,
        ParameterTranslationMode mode) =>
        options.UseAdoNetSqlite(connectionString, adoNet => adoNet.UseParameterizedCollectionMode(mode));

    public Task InitializeDatabaseAsync(DbContext context, CancellationToken cancellationToken) =>
        context.Database.EnsureCreatedAsync(cancellationToken);

    public Task CleanupDatabaseAsync(DbContext context, CancellationToken cancellationToken) =>
        context.Database.EnsureDeletedAsync(cancellationToken);

    public DbConnection CreateConnection(string connectionString) => new SqliteConnection(connectionString);

    public void Configure(DbContextOptionsBuilder options, DbConnection connection) =>
        options.UseAdoNetSqlite(connection);

    public IReadOnlyList<IndexColumnMetadata> GetIndexColumns(DbConnection openConnection, string tableName, string indexName)
    {
        using var command = openConnection.CreateCommand();
        var escapedName = indexName.Replace("'", "''", StringComparison.Ordinal);
        command.CommandText = $"PRAGMA index_xinfo('{escapedName}')";
        using var reader = command.ExecuteReader();
        var columns = new List<IndexColumnMetadata>();
        var ordinalIndex = reader.GetOrdinal("seqno");
        var nameIndex = reader.GetOrdinal("name");
        var descendingIndex = reader.GetOrdinal("desc");
        var keyIndex = reader.GetOrdinal("key");
        while (reader.Read())
        {
            if (reader.GetInt32(keyIndex) == 0 || reader.IsDBNull(nameIndex))
            {
                continue;
            }

            columns.Add(new IndexColumnMetadata(reader.GetString(nameIndex), reader.GetInt32(ordinalIndex), reader.GetInt32(descendingIndex) != 0));
        }

        return columns;
    }

    public IReadOnlyList<DatabaseTypeDefinition> DiscoverSupplementalTypes(DbConnection openConnection)
    {
        using var command = openConnection.CreateCommand();
        command.CommandText = """
            SELECT DISTINCT trim(column_info.type) AS type_name
            FROM sqlite_schema AS schema_info,
                 pragma_table_info(schema_info.name) AS column_info
            WHERE schema_info.type = 'table'
              AND column_info.type IS NOT NULL
              AND trim(column_info.type) <> ''
            ORDER BY type_name
            """;

        using var reader = command.ExecuteReader();
        var types = new List<DatabaseTypeDefinition>();
        while (reader.Read())
        {
            var typeName = reader.GetString(0);
            types.Add(new DatabaseTypeDefinition(
                typeName,
                ClrTypeName: null,
                ProviderTypeId: null,
                MaximumLength: null,
                MaximumPrecision: null,
                MaximumScale: null,
                IsNullable: null,
                IsFixedLength: null,
                IsUnsigned: null,
                DiscoverySource: "SQLite schema catalog (declared column types in existing tables)",
                RawMetadata: new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Scope"] = "Types currently used by table columns"
                }));
        }

        return types;
    }
}

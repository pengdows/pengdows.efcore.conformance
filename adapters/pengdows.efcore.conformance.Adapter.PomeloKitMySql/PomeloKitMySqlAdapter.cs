using Microsoft.EntityFrameworkCore;
using Pomelo.EntityFrameworkCore.MySql.Infrastructure;

namespace pengdows.efcore.conformance.Adapter.PomeloKitMySql;

/// <summary>
///     Adapter for the EF Core 10 Pomelo port in the local <c>pomelo-kit</c> checkout (commit 1217f926). That is the Pomelo
///     build this comparison measures; the published Pomelo package has no EF Core 10 release. Declares only the base relational
///     contract, because the behavior suites that use this adapter test MySQL behavior through EF's public API alone.
/// </summary>
public sealed class PomeloKitMySqlAdapter : IProviderAdapter
{
    private static readonly ProviderCapabilities DeclaredCapabilities = new(
        new HashSet<string>(StringComparer.Ordinal) { "relational" },
        new HashSet<string>(ProviderCapabilities.KnownFeatures.Where(feature => feature != "relational"), StringComparer.Ordinal));

    public string Name => "Pomelo EF Core 10 port (pomelo-kit 1217f926)";

    public string Version => typeof(MySqlDbContextOptionsBuilderExtensions).Assembly.GetName().Version?.ToString() ?? "unknown";

    public ProviderCapabilities Capabilities => DeclaredCapabilities;

    // The server's own version, detected once per connection string: the adapter must not claim a version the server is not.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, ServerVersion> DetectedVersions = new(StringComparer.Ordinal);

    private static ServerVersion VersionFor(string connectionString) =>
        DetectedVersions.GetOrAdd(connectionString, ServerVersion.AutoDetect);

    public void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options.UseMySql(connectionString, VersionFor(connectionString));

    public Task InitializeDatabaseAsync(DbContext context, CancellationToken cancellationToken) =>
        context.Database.EnsureCreatedAsync(cancellationToken);

    public Task CleanupDatabaseAsync(DbContext context, CancellationToken cancellationToken) =>
        context.Database.EnsureDeletedAsync(cancellationToken);
}

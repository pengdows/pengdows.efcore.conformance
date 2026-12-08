using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;

namespace pengdows.efcore.conformance.MySql.Behavior;

/// <summary>
///     Loads the adapter under test and opens contexts for it. Schema is created once per run, through the adapter's own
///     initialization hook, so the same tests run unchanged against every MySQL adapter.
/// </summary>
internal static class BehaviourRuntime
{
    private static readonly Lazy<IProviderAdapter> LoadedAdapter = new(() => ProviderAdapterLoader.Load(
        RequiredEnvironmentVariable("PENGDOWS_EFCORE_ADAPTER_ASSEMBLY"),
        RequiredEnvironmentVariable("PENGDOWS_EFCORE_ADAPTER_TYPE")));

    private static readonly SemaphoreSlim SchemaGate = new(1, 1);
    private static bool schemaCreated;

    public static IProviderAdapter Adapter => LoadedAdapter.Value;

    public static string ConnectionString => RequiredEnvironmentVariable("PENGDOWS_EFCORE_CONFORMANCE_CONNECTION_STRING");

    public static async Task<BehaviourContext> OpenAsync(CancellationToken cancellationToken)
    {
        var options = new DbContextOptionsBuilder<BehaviourContext>();
        Adapter.Configure(options, ConnectionString);
        var context = new BehaviourContext(options.Options);

        await SchemaGate.WaitAsync(cancellationToken);
        try
        {
            if (!schemaCreated)
            {
                await Adapter.InitializeDatabaseAsync(context, cancellationToken);
                schemaCreated = true;
            }
        }
        finally
        {
            SchemaGate.Release();
        }

        return context;
    }

    private static string RequiredEnvironmentVariable(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Set {name} to run the MySQL behaviour suite.");
}

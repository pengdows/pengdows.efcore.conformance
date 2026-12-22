using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using pengdows.efcore.conformance;
using Xunit;

using pengdows.efcore.conformance.EF10.Relational;

namespace pengdows.efcore.conformance.EF10.Services;

/// <summary>Migration scripts come only from the IMigrator service; EF has no Database method that returns one.</summary>
[Collection(ServiceTestCollection.Name)]
[CapabilityRequirement("migrations")]
public sealed class MigrationScriptTests
{
    [Fact]
    [BehavioralCoverage("EF10-MIGRATION-SCRIPT-APPLY-SYNC",
        "Microsoft.EntityFrameworkCore.Migrations.IMigrator.GenerateScript",
        "System.Data.Common.DbCommand.ExecuteNonQuery")]
    public void GeneratedMigrationScript_AppliesAndCreatesSchemaSynchronously()
    {
        ProviderTestRuntime.RequireCapability("migrations");
        using var context = ProviderTestRuntime.CreateContext();
        context.Database.EnsureDeleted();
        context.Database.EnsureCreated();
        var script = context.GetService<IMigrator>().GenerateScript(
            Migration.InitialDatabase,
            "20261029000101_EF10Probe");
        var connection = context.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            connection.Open();
        }

        ExecuteSqlStatements(connection, script);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM ef10conformance_migrationprobe";
        Assert.Equal(0L, Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(new[] { "20261029000101_EF10Probe" }, context.Database.GetAppliedMigrations());
        context.Database.EnsureDeleted();
    }

    [Fact]
    [BehavioralCoverage("EF10-MIGRATION-SCRIPT-APPLY-ASYNC",
        "Microsoft.EntityFrameworkCore.Migrations.IMigrator.GenerateScript",
        "System.Data.Common.DbCommand.ExecuteNonQueryAsync")]
    public async Task GeneratedMigrationScript_AppliesAndCreatesSchemaAsynchronously()
    {
        ProviderTestRuntime.RequireCapability("migrations");
        await using var context = ProviderTestRuntime.CreateContext();
        await context.Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var script = context.GetService<IMigrator>().GenerateScript(
            Migration.InitialDatabase,
            "20261029000101_EF10Probe");
        var connection = context.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await ExecuteSqlStatementsAsync(connection, script, TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM ef10conformance_migrationprobe";
        Assert.Equal(0L, Convert.ToInt64(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken), System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(new[] { "20261029000101_EF10Probe" }, await context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
        await context.Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    [BehavioralCoverage("EF10-MIGRATION-IDEMPOTENT-SCRIPT-DISPOSITION-SYNC",
        "Microsoft.EntityFrameworkCore.Migrations.IMigrator.GenerateScript",
        "System.Data.Common.DbCommand.ExecuteNonQuery")]
    public void IdempotentMigrationScript_MatchesDeclaredSupportSynchronously()
    {
        const string capability = "idempotent-migration-scripts";
        using var context = ProviderTestRuntime.CreateContext();
        var migrator = context.GetService<IMigrator>();
        if (ProviderTestRuntime.Adapter.Capabilities.UnsupportedFeatures.Contains(capability))
        {
            Assert.Throws<NotSupportedException>(() => migrator.GenerateScript(
                Migration.InitialDatabase,
                "20261029000101_EF10Probe",
                MigrationsSqlGenerationOptions.Idempotent));
            return;
        }

        Assert.Contains(capability, ProviderTestRuntime.Adapter.Capabilities.SupportedFeatures);
        context.Database.EnsureDeleted();
        context.Database.EnsureCreated();
        var script = migrator.GenerateScript(
            Migration.InitialDatabase,
            "20261029000101_EF10Probe",
            MigrationsSqlGenerationOptions.Idempotent);
        var connection = context.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open) connection.Open();
        ExecuteSqlStatements(connection, script);
        ExecuteSqlStatements(connection, script);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM ef10conformance_migrationprobe";
        Assert.Equal(0L, Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    [BehavioralCoverage("EF10-MIGRATION-IDEMPOTENT-SCRIPT-DISPOSITION-ASYNC",
        "Microsoft.EntityFrameworkCore.Migrations.IMigrator.GenerateScript",
        "System.Data.Common.DbCommand.ExecuteNonQueryAsync")]
    public async Task IdempotentMigrationScript_MatchesDeclaredSupportAsynchronously()
    {
        const string capability = "idempotent-migration-scripts";
        await using var context = ProviderTestRuntime.CreateContext();
        var migrator = context.GetService<IMigrator>();
        if (ProviderTestRuntime.Adapter.Capabilities.UnsupportedFeatures.Contains(capability))
        {
            Assert.Throws<NotSupportedException>(() => migrator.GenerateScript(
                Migration.InitialDatabase,
                "20261029000101_EF10Probe",
                MigrationsSqlGenerationOptions.Idempotent));
            return;
        }

        Assert.Contains(capability, ProviderTestRuntime.Adapter.Capabilities.SupportedFeatures);
        await context.Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var script = migrator.GenerateScript(
            Migration.InitialDatabase,
            "20261029000101_EF10Probe",
            MigrationsSqlGenerationOptions.Idempotent);
        var connection = context.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await ExecuteSqlStatementsAsync(connection, script, TestContext.Current.CancellationToken);
        await ExecuteSqlStatementsAsync(connection, script, TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM ef10conformance_migrationprobe";
        Assert.Equal(0L, Convert.ToInt64(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken), System.Globalization.CultureInfo.InvariantCulture));
    }

    private static void ExecuteSqlStatements(System.Data.Common.DbConnection connection, string script)
    {
        script = script.Replace("START TRANSACTION\n", "START TRANSACTION;\n", StringComparison.Ordinal)
            .Replace("START TRANSACTION\r\n", "START TRANSACTION;\r\n", StringComparison.Ordinal);
        foreach (var statement in SplitSqlStatements(script))
        {
            using var command = connection.CreateCommand();
            command.CommandText = statement;
            command.ExecuteNonQuery();
        }
    }

    private static async Task ExecuteSqlStatementsAsync(
        System.Data.Common.DbConnection connection,
        string script,
        CancellationToken cancellationToken)
    {
        script = script.Replace("START TRANSACTION\n", "START TRANSACTION;\n", StringComparison.Ordinal)
            .Replace("START TRANSACTION\r\n", "START TRANSACTION;\r\n", StringComparison.Ordinal);
        foreach (var statement in SplitSqlStatements(script))
        {
            await using var command = connection.CreateCommand();
            command.CommandText = statement;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static IEnumerable<string> SplitSqlStatements(string script)
    {
        var statement = new System.Text.StringBuilder();
        var blockDepth = 0;
        foreach (var line in script.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.Equals("BEGIN", StringComparison.OrdinalIgnoreCase))
            {
                blockDepth++;
            }

            statement.AppendLine(line);
            if (trimmed.Equals("END;", StringComparison.OrdinalIgnoreCase)
                || trimmed.Equals("END", StringComparison.OrdinalIgnoreCase))
            {
                blockDepth--;
            }

            if (blockDepth == 0 && trimmed.EndsWith(';'))
            {
                yield return statement.ToString().Trim();
                statement.Clear();
            }
        }

        if (statement.Length > 0 && !string.IsNullOrWhiteSpace(statement.ToString()))
        {
            yield return statement.ToString().Trim();
        }
    }
}

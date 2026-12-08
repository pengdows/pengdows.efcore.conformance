using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("migrations")]
public sealed class MigrationsTests
{
    [Fact]
    [BehavioralCoverage("EF10-MIGRATIONS-ADD-CONSTRAINTS-SYNC",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AddPrimaryKey",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AddUniqueConstraint",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AddForeignKey",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.CreateIndex",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.CreateSequence")]
    public void MigrationBuilder_ColumnAndCompositeOverloadsProduceMatchingOperations()
    {
        var builder = new MigrationBuilder("Microsoft.EntityFrameworkCore.Sqlite");
        builder.AddPrimaryKey("pk_single", "records", "id");
        builder.AddPrimaryKey("pk_composite", "records", ["tenant", "id"]);
        builder.AddUniqueConstraint("uq_single", "records", "code");
        builder.AddUniqueConstraint("uq_composite", "records", ["tenant", "code"]);
        builder.AddForeignKey("fk_single", "records", "parentid", "parents", principalColumn: "id");
        builder.AddForeignKey("fk_composite", "records", ["tenant", "parentid"], "parents", principalColumns: ["tenant", "id"]);
        builder.CreateIndex("ix_single", "records", "code", unique: true, filter: "code IS NOT NULL");
        builder.CreateIndex("ix_composite", "records", ["tenant", "code"], descending: [false, true]);
        builder.CreateSequence("sequence_default", startValue: 4, incrementBy: 3, cyclic: true);
        builder.CreateSequence<long>("sequence_typed", startValue: 8, incrementBy: 2);

        Assert.Collection(
            builder.Operations,
            operation => Assert.Equal(new[] { "id" }, Assert.IsType<AddPrimaryKeyOperation>(operation).Columns),
            operation => Assert.Equal(new[] { "tenant", "id" }, Assert.IsType<AddPrimaryKeyOperation>(operation).Columns),
            operation => Assert.Equal(new[] { "code" }, Assert.IsType<AddUniqueConstraintOperation>(operation).Columns),
            operation => Assert.Equal(new[] { "tenant", "code" }, Assert.IsType<AddUniqueConstraintOperation>(operation).Columns),
            operation => Assert.Equal(new[] { "parentid" }, Assert.IsType<AddForeignKeyOperation>(operation).Columns),
            operation => Assert.Equal(new[] { "tenant", "parentid" }, Assert.IsType<AddForeignKeyOperation>(operation).Columns),
            operation => Assert.True(Assert.IsType<CreateIndexOperation>(operation).IsUnique),
            operation => Assert.Equal(new[] { false, true }, Assert.IsType<CreateIndexOperation>(operation).IsDescending),
            operation => Assert.Equal(4L, Assert.IsType<CreateSequenceOperation>(operation).StartValue),
            operation => Assert.Equal(typeof(long), Assert.IsType<CreateSequenceOperation>(operation).ClrType));
    }

    [Fact]
    [BehavioralCoverage("EF10-MIGRATIONS-ADD-CONSTRAINTS-SYNC",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.InsertData",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DeleteData",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.UpdateData")]
    public void MigrationBuilder_DataOverloadsPreserveScalarBatchAndMatrixValues()
    {
        var builder = new MigrationBuilder("Microsoft.EntityFrameworkCore.Sqlite");
        builder.InsertData("records", "value", 1);
        builder.InsertData("records", "value", "INTEGER", 2);
        builder.InsertData("records", ["id", "value"], [3, "three"]);
        builder.InsertData("records", ["id", "value"], ["INTEGER", "TEXT"], [4, "four"]);
        builder.InsertData("records", "value", [5, 6]);
        builder.InsertData("records", "value", "INTEGER", [7, 8]);
        builder.InsertData("records", ["id", "value"], new object[,] { { 9, "nine" }, { 10, "ten" } });
        builder.InsertData("records", ["id", "value"], ["INTEGER", "TEXT"], new object[,] { { 11, "eleven" } });

        builder.DeleteData("records", "id", 1);
        builder.DeleteData("records", "id", "INTEGER", 2);
        builder.DeleteData("records", ["tenant", "id"], [3, 4]);
        builder.DeleteData("records", ["tenant", "id"], ["INTEGER", "INTEGER"], [5, 6]);
        builder.DeleteData("records", "id", [7, 8]);
        builder.DeleteData("records", "id", "INTEGER", [9, 10]);
        builder.DeleteData("records", ["tenant", "id"], new object[,] { { 11, 12 }, { 13, 14 } });
        builder.DeleteData("records", ["tenant", "id"], ["INTEGER", "INTEGER"], new object[,] { { 15, 16 } });

        builder.UpdateData("records", "id", 1, "value", 2);
        builder.UpdateData("records", "id", 2, ["value", "label"], [3, "three"]);
        builder.UpdateData("records", ["tenant", "id"], [3, 4], "value", 5);
        builder.UpdateData("records", ["tenant", "id"], [5, 6], ["value", "label"], [7, "seven"]);
        builder.UpdateData("records", ["tenant", "id"], ["INTEGER", "INTEGER"], [8, 9], ["value", "label"], ["INTEGER", "TEXT"], [10, "ten"]);
        builder.UpdateData("records", "id", [11, 12], "value", [13, 14]);
        builder.UpdateData("records", "id", [15, 16], ["value", "label"], new object[,] { { 17, "seventeen" }, { 18, "eighteen" } });
        builder.UpdateData("records", ["tenant", "id"], new object[,] { { 19, 20 } }, "value", [21]);
        builder.UpdateData("records", ["tenant", "id"], new object[,] { { 22, 23 } }, ["value", "label"], new object[,] { { 24, "twenty-four" } });
        builder.UpdateData("records", ["tenant", "id"], ["INTEGER", "INTEGER"], new object[,] { { 25, 26 } }, ["value", "label"], ["INTEGER", "TEXT"], new object[,] { { 27, "twenty-seven" } });

        Assert.Equal(26, builder.Operations.Count);
        Assert.Equal(8, builder.Operations.OfType<InsertDataOperation>().Count());
        Assert.Equal(8, builder.Operations.OfType<DeleteDataOperation>().Count());
        Assert.Equal(10, builder.Operations.OfType<UpdateDataOperation>().Count());
        Assert.Equal(new object[,] { { 9, "nine" }, { 10, "ten" } }, Assert.IsType<InsertDataOperation>(builder.Operations[6]).Values);
        Assert.Equal(new object[,] { { 11, 12 }, { 13, 14 } }, Assert.IsType<DeleteDataOperation>(builder.Operations[14]).KeyValues);
        Assert.Equal(new object[,] { { 27, "twenty-seven" } }, Assert.IsType<UpdateDataOperation>(builder.Operations[25]).Values);
    }

    [Fact]
    [BehavioralCoverage("EF10-MIGRATIONS-ADD-CONSTRAINTS-SYNC",
        "Microsoft.EntityFrameworkCore.Migrations.Operations.Builders.OperationBuilder<Microsoft.EntityFrameworkCore.Migrations.Operations.AddForeignKeyOperation> ForeignKey(System.String name, System.Linq.Expressions.Expression<System.Func<TColumns, System.Object>> column, System.String principalTable, System.String principalColumn = null, System.String principalSchema = null, Microsoft.EntityFrameworkCore.Migrations.ReferentialAction onUpdate = NoAction, Microsoft.EntityFrameworkCore.Migrations.ReferentialAction onDelete = NoAction)",
        "Microsoft.EntityFrameworkCore.Migrations.Operations.Builders.OperationBuilder<Microsoft.EntityFrameworkCore.Migrations.Operations.AddForeignKeyOperation> ForeignKey(System.String name, System.Linq.Expressions.Expression<System.Func<TColumns, System.Object>> columns, System.String principalTable, System.String[] principalColumns, System.String principalSchema = null, Microsoft.EntityFrameworkCore.Migrations.ReferentialAction onUpdate = NoAction, Microsoft.EntityFrameworkCore.Migrations.ReferentialAction onDelete = NoAction)")]
    public void CreateTableBuilder_ForeignKeyExpressionOverloadsCaptureColumnSets()
    {
        var builder = new MigrationBuilder("Microsoft.EntityFrameworkCore.Sqlite");
        builder.CreateTable(
            name: "children",
            columns: table => new
            {
                TenantId = table.Column<int>(nullable: false),
                ParentId = table.Column<int>(nullable: false)
            },
            constraints: table =>
            {
                table.ForeignKey("fk_parent", row => row.ParentId, "parents", "id");
                table.ForeignKey("fk_tenant_parent", row => new { row.TenantId, row.ParentId }, "parents", ["tenant", "id"]);
            });

        var operation = Assert.IsType<CreateTableOperation>(Assert.Single(builder.Operations));
        Assert.Equal(new[] { "ParentId" }, operation.ForeignKeys[0].Columns);
        Assert.Equal(new[] { "TenantId", "ParentId" }, operation.ForeignKeys[1].Columns);
        Assert.Equal(new[] { "tenant", "id" }, operation.ForeignKeys[1].PrincipalColumns);
    }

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

    [Fact]
    [BehavioralCoverage("EF10-MIGRATIONS-APPLY-ASYNC", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.GetMigrations", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.MigrateAsync", "System.Threading.Tasks.Task MigrateAsync(Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade databaseFacade, System.String targetMigration, System.Threading.CancellationToken cancellationToken = null)", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.GetAppliedMigrationsAsync", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.GetPendingMigrationsAsync", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.HasPendingModelChanges", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlInterpolatedAsync", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.SqlQuery", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AddColumn", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.CreateIndex", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.InsertData", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.RenameColumn", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DropIndex", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.UpdateData", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DeleteData", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DropColumn", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.CreateTable", "Microsoft.EntityFrameworkCore.Migrations.Operations.Builders.CreateTableBuilder`1", "Microsoft.EntityFrameworkCore.Migrations.Operations.Builders.CreateTableBuilder`1.PrimaryKey", "Microsoft.EntityFrameworkCore.Migrations.Operations.Builders.CreateTableBuilder`1.ForeignKey", "Microsoft.EntityFrameworkCore.Migrations.Operations.Builders.CreateTableBuilder`1.UniqueConstraint", "Microsoft.EntityFrameworkCore.Migrations.Operations.Builders.CreateTableBuilder`1.CheckConstraint", "Microsoft.EntityFrameworkCore.Migrations.ReferentialAction", "Microsoft.EntityFrameworkCore.Migrations.ReferentialAction.Restrict", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DropTable", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.RenameTable", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.Sql", "Microsoft.EntityFrameworkCore.Migrations.MigrationAttribute", "Microsoft.EntityFrameworkCore.Migrations.MigrationAttribute..ctor", "Microsoft.EntityFrameworkCore.Migrations.MigrationAttribute.Id", "Microsoft.EntityFrameworkCore.Migrations.Migration.TargetModel", "Microsoft.EntityFrameworkCore.Migrations.Migration.UpOperations", "Microsoft.EntityFrameworkCore.Migrations.Migration.DownOperations")]
    public async Task MigrateAsync_AppliesMigrationAndPersistsValues()
    {
        ProviderTestRuntime.RequireCapability("migrations");
        var cancellationToken = TestContext.Current.CancellationToken;
        var id = Guid.NewGuid();
        const int expected = 314159;

        try
        {
            await using (var migrate = ProviderTestRuntime.CreateContext())
            {
                await migrate.Database.EnsureDeletedAsync(cancellationToken);
                var migrationIds = new[] { "20261029000101_EF10Probe", "20261029000102_EF10MigrationOperations", "20261029000103_EF10MigrationChanges", "20261029000104_EF10MigrationRenameTable", "20261029000105_EF10MigrationSqlOperation", "20261029000106_EF10MigrationIndexRename", "20261029000107_EF10MigrationCheckConstraint", "20261029000108_EF10MigrationAddConstraints", "20261030000103_EF10AlterDatabaseCollation", "20261030000104_EF10SequenceOperations" };
                Assert.Equal(migrationIds, migrate.Database.GetMigrations());
                var portableMigrations = migrationIds.Take(5).ToArray();
                await migrate.Database.MigrateAsync(portableMigrations[^1], cancellationToken);
                var appliedAfterFirstRun = await migrate.Database.GetAppliedMigrationsAsync(cancellationToken);
                await migrate.Database.MigrateAsync(portableMigrations[^1], cancellationToken);
                Assert.True(migrate.Database.HasPendingModelChanges());
                Assert.Equal(portableMigrations, appliedAfterFirstRun);
                Assert.Equal(appliedAfterFirstRun, await migrate.Database.GetAppliedMigrationsAsync(cancellationToken));
                Assert.Equal(migrationIds.Skip(portableMigrations.Length), await migrate.Database.GetPendingMigrationsAsync(cancellationToken));
                Assert.Equal(1, await migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ef10conformance_migrationprobe_renamed (id, value, description) VALUES ({id}, {expected}, {"async row"})",
                    cancellationToken));
                Assert.Equal(1, await migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ef10conformance_migrationchild (id, probeid, code) VALUES ({Guid.NewGuid()}, {id}, {"child-async"})",
                    cancellationToken));
                Assert.Equal(4242, await migrate.Database.SqlQuery<int>(
                    $"SELECT value AS \"Value\" FROM ef10conformance_migrationsql WHERE id = {1}")
                    .SingleAsync(cancellationToken));
                await Assert.ThrowsAnyAsync<DbException>(() => migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ef10conformance_migrationchild (id, probeid, code) VALUES ({Guid.NewGuid()}, {id}, {string.Empty})",
                    cancellationToken));
                await Assert.ThrowsAnyAsync<DbException>(() => migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ef10conformance_migrationchild (id, probeid, code) VALUES ({Guid.NewGuid()}, {id}, {"child-async"})",
                    cancellationToken));
                await Assert.ThrowsAnyAsync<DbException>(() => migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ef10conformance_migrationchild (id, probeid, code) VALUES ({Guid.NewGuid()}, {Guid.NewGuid()}, {"orphan-async"})",
                    cancellationToken));
                Assert.Equal(1, await migrate.Database.SqlQuery<int>(
                    $"SELECT COUNT(*) AS \"Value\" FROM ef10conformance_migrationchild child INNER JOIN ef10conformance_migrationprobe_renamed probe ON child.probeid = probe.id WHERE probe.id = {id}")
                    .SingleAsync(cancellationToken));
                await Assert.ThrowsAnyAsync<DbException>(() => migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM ef10conformance_migrationprobe_renamed WHERE id = {id}", cancellationToken));
            }

            await using (var verify = ProviderTestRuntime.CreateContext())
            {
                var actual = await verify.Database.SqlQuery<int>(
                        $"SELECT value AS \"Value\" FROM ef10conformance_migrationprobe_renamed WHERE id = {id}")
                    .SingleAsync(cancellationToken);
                var description = await verify.Database.SqlQuery<string>(
                        $"SELECT description AS \"Value\" FROM ef10conformance_migrationprobe_renamed WHERE id = {id}")
                    .SingleAsync(cancellationToken);
                var seeded = await verify.Database.SqlQuery<int>(
                        $"SELECT value AS \"Value\" FROM ef10conformance_migrationprobe_renamed WHERE id = {Guid.Parse("3a34d6d8-aef0-42af-a248-28a2d82a6520")}")
                    .SingleAsync(cancellationToken);
                Assert.Equal(expected, actual);
                Assert.Equal("async row", description);
                Assert.Equal(314159, seeded);
                Assert.Equal(1, await verify.Database.SqlQuery<int>(
                    $"SELECT COUNT(*) AS \"Value\" FROM ef10conformance_migrationchild WHERE probeid = {id}")
                    .SingleAsync(cancellationToken));
            }

            await using (var rollback = ProviderTestRuntime.CreateContext())
            {
                await rollback.Database.MigrateAsync("20261029000101_EF10Probe", cancellationToken);
                Assert.Equal(new[] { "20261029000101_EF10Probe" }, await rollback.Database.GetAppliedMigrationsAsync(cancellationToken));
            }

            await using (var verifyRollback = ProviderTestRuntime.CreateContext())
            {
                Assert.Equal(0, await verifyRollback.Database.SqlQuery<int>(
                    $"SELECT COUNT(*) AS \"Value\" FROM ef10conformance_migrationprobe WHERE id = {Guid.Parse("3a34d6d8-aef0-42af-a248-28a2d82a6520")}")
                    .SingleAsync(cancellationToken));
                Assert.Equal(1, await verifyRollback.Database.SqlQuery<int>(
                    $"SELECT COUNT(*) AS \"Value\" FROM ef10conformance_migrationprobe WHERE id = {id}")
                    .SingleAsync(cancellationToken));
            }

            await using (var reapply = ProviderTestRuntime.CreateContext())
            {
                await reapply.Database.MigrateAsync("20261029000105_EF10MigrationSqlOperation", cancellationToken);
            }

            await using var verifyReapply = ProviderTestRuntime.CreateContext();
            Assert.Equal(314159, await verifyReapply.Database.SqlQuery<int>(
                    $"SELECT value AS \"Value\" FROM ef10conformance_migrationprobe_renamed WHERE id = {Guid.Parse("3a34d6d8-aef0-42af-a248-28a2d82a6520")}")
                .SingleAsync(cancellationToken));
            Assert.Equal(4242, await verifyReapply.Database.SqlQuery<int>(
                    $"SELECT value AS \"Value\" FROM ef10conformance_migrationsql WHERE id = {1}")
                .SingleAsync(cancellationToken));
        }
        finally
        {
            await using var cleanup = ProviderTestRuntime.CreateContext();
            await cleanup.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    [Fact]
    [BehavioralCoverage("EF10-MIGRATIONS-APPLY-SYNC", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.GetMigrations", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.Migrate", "System.Void Migrate(Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade databaseFacade, System.String targetMigration)", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.GetAppliedMigrations", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.GetPendingMigrations", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.HasPendingModelChanges", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlInterpolated", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.SqlQuery", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AddColumn", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.CreateIndex", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.InsertData", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.RenameColumn", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DropIndex", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.UpdateData", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DeleteData", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DropColumn", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.CreateTable", "Microsoft.EntityFrameworkCore.Migrations.Operations.Builders.CreateTableBuilder`1", "Microsoft.EntityFrameworkCore.Migrations.Operations.Builders.CreateTableBuilder`1.PrimaryKey", "Microsoft.EntityFrameworkCore.Migrations.Operations.Builders.CreateTableBuilder`1.ForeignKey", "Microsoft.EntityFrameworkCore.Migrations.Operations.Builders.CreateTableBuilder`1.UniqueConstraint", "Microsoft.EntityFrameworkCore.Migrations.Operations.Builders.CreateTableBuilder`1.CheckConstraint", "Microsoft.EntityFrameworkCore.Migrations.ReferentialAction", "Microsoft.EntityFrameworkCore.Migrations.ReferentialAction.Restrict", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DropTable", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.RenameTable", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.Sql", "Microsoft.EntityFrameworkCore.Migrations.MigrationAttribute", "Microsoft.EntityFrameworkCore.Migrations.MigrationAttribute..ctor", "Microsoft.EntityFrameworkCore.Migrations.MigrationAttribute.Id", "Microsoft.EntityFrameworkCore.Migrations.Migration.TargetModel", "Microsoft.EntityFrameworkCore.Migrations.Migration.UpOperations", "Microsoft.EntityFrameworkCore.Migrations.Migration.DownOperations")]
    public async Task Migrate_AppliesMigrationAndPersistsValuesSynchronously()
    {
        ProviderTestRuntime.RequireCapability("migrations");
        var id = Guid.NewGuid();
        const int expected = 271828;

        try
        {
            await using (var migrate = ProviderTestRuntime.CreateContext())
            {
                await migrate.Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);
                var migrationIds = new[] { "20261029000101_EF10Probe", "20261029000102_EF10MigrationOperations", "20261029000103_EF10MigrationChanges", "20261029000104_EF10MigrationRenameTable", "20261029000105_EF10MigrationSqlOperation", "20261029000106_EF10MigrationIndexRename", "20261029000107_EF10MigrationCheckConstraint", "20261029000108_EF10MigrationAddConstraints", "20261030000103_EF10AlterDatabaseCollation", "20261030000104_EF10SequenceOperations" };
                Assert.Equal(migrationIds, migrate.Database.GetMigrations());
                var portableMigrations = migrationIds.Take(5).ToArray();
                migrate.Database.Migrate(portableMigrations[^1]);
                var appliedAfterFirstRun = migrate.Database.GetAppliedMigrations();
                migrate.Database.Migrate(portableMigrations[^1]);
                Assert.True(migrate.Database.HasPendingModelChanges());
                Assert.Equal(portableMigrations, appliedAfterFirstRun);
                Assert.Equal(appliedAfterFirstRun, migrate.Database.GetAppliedMigrations());
                Assert.Equal(migrationIds.Skip(portableMigrations.Length), migrate.Database.GetPendingMigrations());
                Assert.Equal(1, migrate.Database.ExecuteSqlInterpolated(
                    $"INSERT INTO ef10conformance_migrationprobe_renamed (id, value, description) VALUES ({id}, {expected}, {"sync row"})"));
                Assert.Equal(1, migrate.Database.ExecuteSqlInterpolated(
                    $"INSERT INTO ef10conformance_migrationchild (id, probeid, code) VALUES ({Guid.NewGuid()}, {id}, {"child-sync"})"));
                Assert.Equal(4242, migrate.Database.SqlQuery<int>(
                    $"SELECT value AS \"Value\" FROM ef10conformance_migrationsql WHERE id = {1}")
                    .Single());
                Assert.ThrowsAny<DbException>(() => migrate.Database.ExecuteSqlInterpolated(
                    $"INSERT INTO ef10conformance_migrationchild (id, probeid, code) VALUES ({Guid.NewGuid()}, {id}, {string.Empty})"));
                Assert.ThrowsAny<DbException>(() => migrate.Database.ExecuteSqlInterpolated(
                    $"INSERT INTO ef10conformance_migrationchild (id, probeid, code) VALUES ({Guid.NewGuid()}, {id}, {"child-sync"})"));
                Assert.ThrowsAny<DbException>(() => migrate.Database.ExecuteSqlInterpolated(
                    $"INSERT INTO ef10conformance_migrationchild (id, probeid, code) VALUES ({Guid.NewGuid()}, {Guid.NewGuid()}, {"orphan-sync"})"));
                Assert.Equal(1, migrate.Database.SqlQuery<int>(
                    $"SELECT COUNT(*) AS \"Value\" FROM ef10conformance_migrationchild child INNER JOIN ef10conformance_migrationprobe_renamed probe ON child.probeid = probe.id WHERE probe.id = {id}")
                    .Single());
                Assert.ThrowsAny<DbException>(() => migrate.Database.ExecuteSqlInterpolated(
                    $"DELETE FROM ef10conformance_migrationprobe_renamed WHERE id = {id}"));
            }

            await using (var verify = ProviderTestRuntime.CreateContext())
            {
                Assert.Equal(expected, verify.Database.SqlQuery<int>(
                        $"SELECT value AS \"Value\" FROM ef10conformance_migrationprobe_renamed WHERE id = {id}")
                    .Single());
                Assert.Equal("sync row", verify.Database.SqlQuery<string>(
                        $"SELECT description AS \"Value\" FROM ef10conformance_migrationprobe_renamed WHERE id = {id}")
                    .Single());
                Assert.Equal(314159, verify.Database.SqlQuery<int>(
                        $"SELECT value AS \"Value\" FROM ef10conformance_migrationprobe_renamed WHERE id = {Guid.Parse("3a34d6d8-aef0-42af-a248-28a2d82a6520")}")
                    .Single());
                Assert.Equal(1, verify.Database.SqlQuery<int>(
                    $"SELECT COUNT(*) AS \"Value\" FROM ef10conformance_migrationchild WHERE probeid = {id}")
                    .Single());
            }

            await using (var rollback = ProviderTestRuntime.CreateContext())
            {
                rollback.Database.Migrate("20261029000101_EF10Probe");
                Assert.Equal(new[] { "20261029000101_EF10Probe" }, rollback.Database.GetAppliedMigrations());
            }

            await using (var verifyRollback = ProviderTestRuntime.CreateContext())
            {
                Assert.Equal(0, verifyRollback.Database.SqlQuery<int>(
                    $"SELECT COUNT(*) AS \"Value\" FROM ef10conformance_migrationprobe WHERE id = {Guid.Parse("3a34d6d8-aef0-42af-a248-28a2d82a6520")}")
                    .Single());
                Assert.Equal(1, verifyRollback.Database.SqlQuery<int>(
                    $"SELECT COUNT(*) AS \"Value\" FROM ef10conformance_migrationprobe WHERE id = {id}")
                    .Single());
            }

            await using (var reapply = ProviderTestRuntime.CreateContext())
            {
                reapply.Database.Migrate("20261029000105_EF10MigrationSqlOperation");
            }

            await using var verifyReapply = ProviderTestRuntime.CreateContext();
            Assert.Equal(314159, verifyReapply.Database.SqlQuery<int>(
                    $"SELECT value AS \"Value\" FROM ef10conformance_migrationprobe_renamed WHERE id = {Guid.Parse("3a34d6d8-aef0-42af-a248-28a2d82a6520")}")
                .Single());
            Assert.Equal(4242, verifyReapply.Database.SqlQuery<int>(
                    $"SELECT value AS \"Value\" FROM ef10conformance_migrationsql WHERE id = {1}")
                .Single());
        }
        finally
        {
            await using var cleanup = ProviderTestRuntime.CreateContext();
            await cleanup.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    [Fact]
    [CapabilityRequirement("migration-rename-index")]
    [CapabilityRequirement("migration-check-constraint")]
    [BehavioralCoverage("EF10-MIGRATIONS-INDEX-RENAME-AND-CHECK-CONSTRAINT-ASYNC", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.RenameIndex", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AddCheckConstraint", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DropCheckConstraint")]
    public async Task MigrationIndexRenameAndCheckConstraint_AffectDatabaseBehaviorAsync()
    {
        ProviderTestRuntime.RequireCapability("migration-rename-index");
        var cancellationToken = TestContext.Current.CancellationToken;
        var id = Guid.Parse("3a34d6d8-aef0-42af-a248-28a2d82a6520");
        try
        {
            await using (var migrate = ProviderTestRuntime.CreateContext())
            {
                await migrate.Database.EnsureDeletedAsync(cancellationToken);
                await migrate.Database.MigrateAsync("20261029000107_EF10MigrationCheckConstraint", cancellationToken);
                await Assert.ThrowsAnyAsync<DbException>(() => migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE ef10conformance_migrationprobe_renamed SET value = {-1} WHERE id = {id}", cancellationToken));
            }

            await using (var rollback = ProviderTestRuntime.CreateContext())
            {
                await rollback.Database.MigrateAsync("20261029000105_EF10MigrationSqlOperation", cancellationToken);
                Assert.Equal(314159, await rollback.Database.SqlQuery<int>(
                    $"SELECT value AS \"Value\" FROM ef10conformance_migrationprobe_renamed WHERE id = {id}")
                    .SingleAsync(cancellationToken));
                Assert.Equal(1, await rollback.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE ef10conformance_migrationprobe_renamed SET value = {-1} WHERE id = {id}", cancellationToken));
            }
        }
        finally
        {
            await using var cleanup = ProviderTestRuntime.CreateContext();
            await cleanup.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    [Fact]
    [CapabilityRequirement("migration-rename-index")]
    [CapabilityRequirement("migration-check-constraint")]
    [BehavioralCoverage("EF10-MIGRATIONS-INDEX-RENAME-AND-CHECK-CONSTRAINT-SYNC", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.RenameIndex", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AddCheckConstraint", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DropCheckConstraint")]
    public async Task MigrationIndexRenameAndCheckConstraint_AffectDatabaseBehaviorSynchronously()
    {
        ProviderTestRuntime.RequireCapability("migration-rename-index");
        var id = Guid.Parse("3a34d6d8-aef0-42af-a248-28a2d82a6520");
        try
        {
            await using (var migrate = ProviderTestRuntime.CreateContext())
            {
                await migrate.Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);
                migrate.Database.Migrate("20261029000107_EF10MigrationCheckConstraint");
                Assert.ThrowsAny<DbException>(() => migrate.Database.ExecuteSqlInterpolated(
                    $"UPDATE ef10conformance_migrationprobe_renamed SET value = {-1} WHERE id = {id}"));
            }

            await using (var rollback = ProviderTestRuntime.CreateContext())
            {
                rollback.Database.Migrate("20261029000105_EF10MigrationSqlOperation");
                Assert.Equal(314159, rollback.Database.SqlQuery<int>(
                    $"SELECT value AS \"Value\" FROM ef10conformance_migrationprobe_renamed WHERE id = {id}")
                    .Single());
                Assert.Equal(1, rollback.Database.ExecuteSqlInterpolated(
                    $"UPDATE ef10conformance_migrationprobe_renamed SET value = {-1} WHERE id = {id}"));
            }
        }
        finally
        {
            await using var cleanup = ProviderTestRuntime.CreateContext();
            await cleanup.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    [Fact]
    [CapabilityRequirement("migration-add-constraint-operations")]
    [BehavioralCoverage(
        "EF10-MIGRATIONS-ADD-CONSTRAINTS-ASYNC",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AddPrimaryKey",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AddUniqueConstraint",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AddForeignKey",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.CreateCheckConstraint",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AlterTable",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DropPrimaryKey",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DropUniqueConstraint",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DropForeignKey", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.CreateCheckConstraint", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AlterTable", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AlterColumn", "Microsoft.EntityFrameworkCore.Migrations.Migration.ActiveProvider", "Microsoft.EntityFrameworkCore.Migrations.Migration.InitialDatabase", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.ActiveProvider", "Microsoft.EntityFrameworkCore.Migrations.ReferentialAction.Cascade", "Microsoft.EntityFrameworkCore.Migrations.ReferentialAction.SetNull", "Microsoft.EntityFrameworkCore.Migrations.ReferentialAction.NoAction")]
    public async Task AddConstraintMigration_EnforcesKeysAndRelationshipsAsynchronously()
    {
        ProviderTestRuntime.RequireCapability("migration-add-constraint-operations");
        var cancellationToken = TestContext.Current.CancellationToken;
        var principalId = Guid.NewGuid();
        var nullablePrincipalId = Guid.NewGuid();
        var noActionPrincipalId = Guid.NewGuid();
        var seedId = Guid.Parse("3a34d6d8-aef0-42af-a248-28a2d82a6520");
        try
        {
            await using (var migrate = ProviderTestRuntime.CreateContext())
            {
                await migrate.Database.EnsureDeletedAsync(cancellationToken);
                await migrate.Database.MigrateAsync("20261029000108_EF10MigrationAddConstraints", cancellationToken);
                await using (var metadataConnection = ProviderTestRuntime.CreateConnection())
                {
                    await metadataConnection.OpenAsync(cancellationToken);
                    Assert.Equal("EF10 migration constraints table", ProviderTestRuntime.SchemaCommentMetadataAdapter
                        .GetTableComment(metadataConnection, "ef10conformance_migrationconstraints"));
                }
                Assert.Equal(1, await migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ef10conformance_migrationprobe_renamed (id, value, description) VALUES ({principalId}, {777}, {"cascade principal"})",
                    cancellationToken));
                Assert.Equal(1, await migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ef10conformance_migrationprobe_renamed (id, value, description) VALUES ({nullablePrincipalId}, {778}, {"nullable principal"})",
                    cancellationToken));
                Assert.Equal(1, await migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ef10conformance_migrationprobe_renamed (id, value, description) VALUES ({noActionPrincipalId}, {779}, {"no-action principal"})",
                    cancellationToken));
                Assert.Equal(1, await migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE ef10conformance_migrationprobe_renamed SET value = {3000000000L} WHERE id = {principalId}", cancellationToken));
                Assert.Equal(3000000000L, await migrate.Database.SqlQuery<long>(
                    $"SELECT value AS \"Value\" FROM ef10conformance_migrationprobe_renamed WHERE id = {principalId}")
                    .SingleAsync(cancellationToken));
                Assert.Equal(1, await migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE ef10conformance_migrationprobe_renamed SET value = {777} WHERE id = {principalId}", cancellationToken));
                Assert.Equal(1, await migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ef10conformance_migrationconstraints (id, probeid, nullableprobeid, noactionprobeid, code) VALUES ({1}, {principalId}, {null}, {null}, {"first"})",
                    cancellationToken));
                await Assert.ThrowsAnyAsync<DbException>(() => migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ef10conformance_migrationconstraints (id, probeid, nullableprobeid, noactionprobeid, code) VALUES ({2}, {principalId}, {null}, {null}, {"first"})",
                    cancellationToken));
                await Assert.ThrowsAnyAsync<DbException>(() => migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ef10conformance_migrationconstraints (id, probeid, nullableprobeid, noactionprobeid, code) VALUES ({3}, {Guid.NewGuid()}, {null}, {null}, {"orphan"})",
                    cancellationToken));
                await Assert.ThrowsAnyAsync<DbException>(() => migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ef10conformance_migrationconstraints (id, probeid, nullableprobeid, noactionprobeid, code) VALUES ({4}, {principalId}, {null}, {null}, {string.Empty})",
                    cancellationToken));
                Assert.Equal(1, await migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ef10conformance_migrationconstraints (id, probeid, nullableprobeid, noactionprobeid, code) VALUES ({5}, {seedId}, {nullablePrincipalId}, {null}, {"set-null"})",
                    cancellationToken));
                Assert.Equal(1, await migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ef10conformance_migrationconstraints (id, probeid, nullableprobeid, noactionprobeid, code) VALUES ({6}, {seedId}, {null}, {noActionPrincipalId}, {"no-action"})",
                    cancellationToken));
                await Assert.ThrowsAnyAsync<DbException>(() => migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM ef10conformance_migrationprobe_renamed WHERE id = {noActionPrincipalId}", cancellationToken));
                Assert.Equal(1, await migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM ef10conformance_migrationprobe_renamed WHERE id = {principalId}",
                    cancellationToken));
                Assert.Equal(0, await migrate.Database.SqlQuery<int>(
                    $"SELECT COUNT(*) AS \"Value\" FROM ef10conformance_migrationconstraints WHERE id = {1}")
                    .SingleAsync(cancellationToken));
                Assert.Equal(1, await migrate.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM ef10conformance_migrationprobe_renamed WHERE id = {nullablePrincipalId}", cancellationToken));
                Assert.Equal(1, await migrate.Database.SqlQuery<int>(
                    $"SELECT COUNT(*) AS \"Value\" FROM ef10conformance_migrationconstraints WHERE id = {5} AND nullableprobeid IS NULL")
                    .SingleAsync(cancellationToken));
            }

            await using var rollback = ProviderTestRuntime.CreateContext();
            await rollback.Database.MigrateAsync("20261029000107_EF10MigrationCheckConstraint", cancellationToken);
            Assert.Equal(314159, await rollback.Database.SqlQuery<int>(
                $"SELECT value AS \"Value\" FROM ef10conformance_migrationprobe_renamed WHERE id = {Guid.Parse("3a34d6d8-aef0-42af-a248-28a2d82a6520")}")
                .SingleAsync(cancellationToken));
            await rollback.Database.MigrateAsync(Migration.InitialDatabase, cancellationToken);
            Assert.Empty(await rollback.Database.GetAppliedMigrationsAsync(cancellationToken));
        }
        finally
        {
            await using var cleanup = ProviderTestRuntime.CreateContext();
            await cleanup.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    [Fact]
    [CapabilityRequirement("migration-add-constraint-operations")]
    [BehavioralCoverage(
        "EF10-MIGRATIONS-ADD-CONSTRAINTS-SYNC",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AddPrimaryKey",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AddUniqueConstraint",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AddForeignKey",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.CreateCheckConstraint",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AlterTable",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DropPrimaryKey",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DropUniqueConstraint",
        "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.DropForeignKey", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.CreateCheckConstraint", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AlterTable", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.AlterColumn", "Microsoft.EntityFrameworkCore.Migrations.Migration.ActiveProvider", "Microsoft.EntityFrameworkCore.Migrations.Migration.InitialDatabase", "Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder.ActiveProvider", "Microsoft.EntityFrameworkCore.Migrations.ReferentialAction.Cascade", "Microsoft.EntityFrameworkCore.Migrations.ReferentialAction.SetNull", "Microsoft.EntityFrameworkCore.Migrations.ReferentialAction.NoAction")]
    public async Task AddConstraintMigration_EnforcesKeysAndRelationshipsSynchronously()
    {
        ProviderTestRuntime.RequireCapability("migration-add-constraint-operations");
        var principalId = Guid.NewGuid();
        var nullablePrincipalId = Guid.NewGuid();
        var noActionPrincipalId = Guid.NewGuid();
        var seedId = Guid.Parse("3a34d6d8-aef0-42af-a248-28a2d82a6520");
        try
        {
            await using (var migrate = ProviderTestRuntime.CreateContext())
            {
                await migrate.Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);
                migrate.Database.Migrate("20261029000108_EF10MigrationAddConstraints");
                await using (var metadataConnection = ProviderTestRuntime.CreateConnection())
                {
                    metadataConnection.Open();
                    Assert.Equal("EF10 migration constraints table", ProviderTestRuntime.SchemaCommentMetadataAdapter
                        .GetTableComment(metadataConnection, "ef10conformance_migrationconstraints"));
                }
                Assert.Equal(1, migrate.Database.ExecuteSqlInterpolated(
                    $"INSERT INTO ef10conformance_migrationprobe_renamed (id, value, description) VALUES ({principalId}, {777}, {"cascade principal"})"));
                Assert.Equal(1, migrate.Database.ExecuteSqlInterpolated(
                    $"INSERT INTO ef10conformance_migrationprobe_renamed (id, value, description) VALUES ({nullablePrincipalId}, {778}, {"nullable principal"})"));
                Assert.Equal(1, migrate.Database.ExecuteSqlInterpolated(
                    $"INSERT INTO ef10conformance_migrationprobe_renamed (id, value, description) VALUES ({noActionPrincipalId}, {779}, {"no-action principal"})"));
                Assert.Equal(1, migrate.Database.ExecuteSqlInterpolated(
                    $"UPDATE ef10conformance_migrationprobe_renamed SET value = {3000000000L} WHERE id = {principalId}"));
                Assert.Equal(3000000000L, migrate.Database.SqlQuery<long>(
                    $"SELECT value AS \"Value\" FROM ef10conformance_migrationprobe_renamed WHERE id = {principalId}")
                    .Single());
                Assert.Equal(1, migrate.Database.ExecuteSqlInterpolated(
                    $"UPDATE ef10conformance_migrationprobe_renamed SET value = {777} WHERE id = {principalId}"));
                Assert.Equal(1, migrate.Database.ExecuteSqlInterpolated(
                    $"INSERT INTO ef10conformance_migrationconstraints (id, probeid, nullableprobeid, noactionprobeid, code) VALUES ({1}, {principalId}, {null}, {null}, {"first"})"));
                Assert.ThrowsAny<DbException>(() => migrate.Database.ExecuteSqlInterpolated(
                    $"INSERT INTO ef10conformance_migrationconstraints (id, probeid, nullableprobeid, noactionprobeid, code) VALUES ({2}, {principalId}, {null}, {null}, {"first"})"));
                Assert.ThrowsAny<DbException>(() => migrate.Database.ExecuteSqlInterpolated(
                    $"INSERT INTO ef10conformance_migrationconstraints (id, probeid, nullableprobeid, noactionprobeid, code) VALUES ({3}, {Guid.NewGuid()}, {null}, {null}, {"orphan"})"));
                Assert.ThrowsAny<DbException>(() => migrate.Database.ExecuteSqlInterpolated(
                    $"INSERT INTO ef10conformance_migrationconstraints (id, probeid, nullableprobeid, noactionprobeid, code) VALUES ({4}, {principalId}, {null}, {null}, {string.Empty})"));
                Assert.Equal(1, migrate.Database.ExecuteSqlInterpolated(
                    $"INSERT INTO ef10conformance_migrationconstraints (id, probeid, nullableprobeid, noactionprobeid, code) VALUES ({5}, {seedId}, {nullablePrincipalId}, {null}, {"set-null"})"));
                Assert.Equal(1, migrate.Database.ExecuteSqlInterpolated(
                    $"INSERT INTO ef10conformance_migrationconstraints (id, probeid, nullableprobeid, noactionprobeid, code) VALUES ({6}, {seedId}, {null}, {noActionPrincipalId}, {"no-action"})"));
                Assert.ThrowsAny<DbException>(() => migrate.Database.ExecuteSqlInterpolated(
                    $"DELETE FROM ef10conformance_migrationprobe_renamed WHERE id = {noActionPrincipalId}"));
                Assert.Equal(1, migrate.Database.ExecuteSqlInterpolated(
                    $"DELETE FROM ef10conformance_migrationprobe_renamed WHERE id = {principalId}"));
                Assert.Equal(0, migrate.Database.SqlQuery<int>(
                    $"SELECT COUNT(*) AS \"Value\" FROM ef10conformance_migrationconstraints WHERE id = {1}")
                    .Single());
                Assert.Equal(1, migrate.Database.ExecuteSqlInterpolated(
                    $"DELETE FROM ef10conformance_migrationprobe_renamed WHERE id = {nullablePrincipalId}"));
                Assert.Equal(1, migrate.Database.SqlQuery<int>(
                    $"SELECT COUNT(*) AS \"Value\" FROM ef10conformance_migrationconstraints WHERE id = {5} AND nullableprobeid IS NULL")
                    .Single());
            }

            await using var rollback = ProviderTestRuntime.CreateContext();
            rollback.Database.Migrate("20261029000107_EF10MigrationCheckConstraint");
            Assert.Equal(314159, rollback.Database.SqlQuery<int>(
                $"SELECT value AS \"Value\" FROM ef10conformance_migrationprobe_renamed WHERE id = {Guid.Parse("3a34d6d8-aef0-42af-a248-28a2d82a6520")}")
                .Single());
            rollback.Database.Migrate(Migration.InitialDatabase);
            Assert.Empty(rollback.Database.GetAppliedMigrations());
        }
        finally
        {
            await using var cleanup = ProviderTestRuntime.CreateContext();
            await cleanup.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

}

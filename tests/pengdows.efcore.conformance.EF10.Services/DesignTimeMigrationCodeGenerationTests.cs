using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations.Design;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Reflection;
using pengdows.efcore.conformance;
using pengdows.efcore.conformance.EF10.Relational;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Services;

[Collection(ServiceTestCollection.Name)]
public sealed class DesignTimeMigrationCodeGenerationTests
{
    [Fact]
    [BehavioralCoverage("EF10-DESIGN-REVERSE-ENGINEERING-MODEL", "Microsoft.EntityFrameworkCore.Scaffolding.IDatabaseModelFactory.Create", "Microsoft.EntityFrameworkCore.Scaffolding.DatabaseModelFactoryOptions.Tables", "Microsoft.EntityFrameworkCore.Scaffolding.Metadata.DatabaseModel.Tables", "Microsoft.EntityFrameworkCore.Scaffolding.Metadata.Table.Columns", "Microsoft.EntityFrameworkCore.Scaffolding.Metadata.Table.PrimaryKey", "Microsoft.EntityFrameworkCore.Scaffolding.IReverseEngineerScaffolder.ScaffoldModel", "Microsoft.EntityFrameworkCore.Scaffolding.ScaffoldedModel.ContextFile", "Microsoft.EntityFrameworkCore.DbSet`1.Add", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges")]
    public void DatabaseModelFactory_ReverseEngineersCreatedTable()
    {
        var adapter = ProviderTestRuntime.Adapter as IReverseEngineeringServicesAdapter;
        if (adapter is null)
        {
            Assert.Skip("This provider adapter does not expose reverse-engineering design-time services.");
        }

        var suffix = Guid.NewGuid().ToString("N");
        var tableName = $"ef10scaffold_{suffix}";
        var seededId = 101;
        const string seededDisplayName = "Scaffolded model reads ADO.NET data";
        const string efDisplayName = "Scaffolded model writes EF data";
        using var context = ProviderTestRuntime.CreateContext();
        context.Database.OpenConnection();
        var sqlHelper = context.GetService<ISqlGenerationHelper>();
        var delimitedName = sqlHelper.DelimitIdentifier(tableName);
        using (var command = context.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = $"CREATE TABLE {delimitedName} (id INTEGER NOT NULL PRIMARY KEY, display_name TEXT NOT NULL)";
            command.ExecuteNonQuery();
        }

        using (var command = context.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = $"INSERT INTO {delimitedName} (id, display_name) VALUES (@id, @displayName)";
            var idParameter = command.CreateParameter();
            idParameter.ParameterName = "id";
            idParameter.Value = seededId;
            command.Parameters.Add(idParameter);
            var displayNameParameter = command.CreateParameter();
            displayNameParameter.ParameterName = "displayName";
            displayNameParameter.Value = seededDisplayName;
            command.Parameters.Add(displayNameParameter);
            command.ExecuteNonQuery();
        }

        try
        {
            var services = new ServiceCollection();
            services.AddEntityFrameworkDesignTimeServices();
            services.AddDbContextDesignTimeServices(context);
            var typeMappingSource = context.GetService<IRelationalTypeMappingSource>();
            services.AddSingleton<IRelationalTypeMappingSource>(typeMappingSource);
            services.AddSingleton<ITypeMappingSource>(typeMappingSource);
            adapter.ConfigureReverseEngineeringServices(services);
            new EntityFrameworkRelationalDesignServicesBuilder(services).TryAddCoreServices();
            using var serviceProvider = services.BuildServiceProvider();
            var factory = serviceProvider.GetRequiredService<IDatabaseModelFactory>();
            var database = factory.Create(ProviderTestRuntime.ConnectionString, new DatabaseModelFactoryOptions([tableName], []));
            var table = Assert.Single(database.Tables);
            Assert.Equal(tableName, table.Name);
            Assert.Contains(table.Columns, column => column.Name == "display_name" && !column.IsNullable);
            Assert.NotNull(table.PrimaryKey);
            Assert.Contains(table.PrimaryKey!.Columns, column => column.Name == "id");

            var scaffolded = serviceProvider.GetRequiredService<IReverseEngineerScaffolder>().ScaffoldModel(
                ProviderTestRuntime.ConnectionString,
                new DatabaseModelFactoryOptions([tableName], []),
                new ModelReverseEngineerOptions(),
                new ModelCodeGenerationOptions
                {
                    RootNamespace = "Conformance.Scaffolded",
                    ModelNamespace = "Conformance.Scaffolded.Models",
                    ContextNamespace = "Conformance.Scaffolded",
                    ContextName = "ScaffoldedContext",
                    Language = "C#",
                    UseNullableReferenceTypes = true,
                    SuppressOnConfiguring = true
                });
            Assert.NotNull(scaffolded.ContextFile);
            Assert.Contains(tableName, scaffolded.ContextFile.Code, StringComparison.Ordinal);
            Assert.Contains("display_name", scaffolded.ContextFile.Code, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("ScaffoldedContext", scaffolded.ContextFile.Code, StringComparison.Ordinal);

            var sourceFiles = new[] { scaffolded.ContextFile }.Concat(scaffolded.AdditionalFiles).ToArray();
            var trustedAssemblies = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))?
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries) ?? [];
            var loadedAssemblies = AppDomain.CurrentDomain.GetAssemblies()
                .Where(assembly => !assembly.IsDynamic && !string.IsNullOrWhiteSpace(assembly.Location))
                .Select(assembly => assembly.Location);
            var references = trustedAssemblies.Concat(loadedAssemblies)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(path => MetadataReference.CreateFromFile(path));
            var compilation = CSharpCompilation.Create(
                $"GeneratedScaffold_{Guid.NewGuid():N}",
                sourceFiles.Select(file => CSharpSyntaxTree.ParseText(file.Code, path: file.Path)),
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            using var assemblyStream = new MemoryStream();
            var emit = compilation.Emit(assemblyStream, cancellationToken: TestContext.Current.CancellationToken);
            Assert.True(emit.Success, string.Join(Environment.NewLine, emit.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));

            assemblyStream.Position = 0;
            var generatedAssembly = Assembly.Load(assemblyStream.ToArray());
            var generatedContextType = generatedAssembly.GetTypes().Single(type => type.Name == "ScaffoldedContext");
            var optionsBuilderType = typeof(DbContextOptionsBuilder<>).MakeGenericType(generatedContextType);
            var generatedOptionsBuilder = (DbContextOptionsBuilder)Activator.CreateInstance(optionsBuilderType)!;
            adapter.Configure(generatedOptionsBuilder, ProviderTestRuntime.ConnectionString);
            var generatedOptions = optionsBuilderType.GetProperties()
                .Single(property => property.Name == nameof(DbContextOptionsBuilder.Options)
                    && property.PropertyType.IsGenericType
                    && property.PropertyType.GetGenericTypeDefinition() == typeof(DbContextOptions<>))
                .GetValue(generatedOptionsBuilder);
            using var generatedContext = (DbContext)Activator.CreateInstance(generatedContextType, generatedOptions)!;

            var setProperty = generatedContextType.GetProperties()
                .Single(property => property.PropertyType.IsGenericType
                    && property.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>));
            var entityType = setProperty.PropertyType.GetGenericArguments()[0];
            var generatedSet = setProperty.GetValue(generatedContext)!;
            var materialized = ((System.Collections.IEnumerable)generatedSet).Cast<object>().Single();
            Assert.Equal(seededId, entityType.GetProperty("Id")!.GetValue(materialized));
            Assert.Equal(seededDisplayName, entityType.GetProperty("DisplayName")!.GetValue(materialized));

            var added = Activator.CreateInstance(entityType)!;
            entityType.GetProperty("Id")!.SetValue(added, seededId + 1);
            entityType.GetProperty("DisplayName")!.SetValue(added, efDisplayName);
            setProperty.PropertyType.GetMethod("Add")!.Invoke(generatedSet, [added]);
            Assert.Equal(1, generatedContext.SaveChanges());

            using var verify = context.Database.GetDbConnection().CreateCommand();
            verify.CommandText = $"SELECT display_name FROM {delimitedName} WHERE id = {seededId + 1}";
            Assert.Equal(efDisplayName, verify.ExecuteScalar());
        }
        finally
        {
            using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = $"DROP TABLE IF EXISTS {delimitedName}";
            command.ExecuteNonQuery();
        }
    }

    [Fact]
    public void SqliteDatabaseModelFactory_PreservesGeneratedColumnExpression()
    {
        var adapter = ProviderTestRuntime.Adapter as IReverseEngineeringServicesAdapter;
        if (adapter is null || !ProviderTestRuntime.Adapter.Name.Contains("SQLite", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Skip("This reverse-engineering contract targets the SQLite provider adapters.");
        }

        var tableName = $"ef10scaffold_generated_{Guid.NewGuid():N}";
        using var context = ProviderTestRuntime.CreateContext();
        context.Database.OpenConnection();
        var quotedTable = context.GetService<ISqlGenerationHelper>().DelimitIdentifier(tableName);
        using (var command = context.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = $"CREATE TABLE {quotedTable} (\"id\" INTEGER PRIMARY KEY, \"base\" INTEGER NOT NULL, \"doubled\" INTEGER GENERATED ALWAYS AS (\"base\" * 2) STORED)";
            command.ExecuteNonQuery();
        }

        try
        {
            var services = new ServiceCollection();
            services.AddEntityFrameworkDesignTimeServices();
            services.AddDbContextDesignTimeServices(context);
            var typeMappingSource = context.GetService<IRelationalTypeMappingSource>();
            services.AddSingleton<IRelationalTypeMappingSource>(typeMappingSource);
            services.AddSingleton<ITypeMappingSource>(typeMappingSource);
            adapter.ConfigureReverseEngineeringServices(services);
            new EntityFrameworkRelationalDesignServicesBuilder(services).TryAddCoreServices();
            using var serviceProvider = services.BuildServiceProvider();
            var model = serviceProvider.GetRequiredService<IDatabaseModelFactory>().Create(
                ProviderTestRuntime.ConnectionString,
                new DatabaseModelFactoryOptions([tableName], []));

            var generated = Assert.Single(Assert.Single(model.Tables).Columns, column => column.Name == "doubled");
            var expectedExpression = ProviderTestRuntime.Adapter.Name.Contains("pengdows", StringComparison.OrdinalIgnoreCase)
                ? "\"base\" * 2"
                : string.Empty;
            Assert.Equal(expectedExpression, generated.ComputedColumnSql);
            Assert.True(generated.IsStored);
        }
        finally
        {
            using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = $"DROP TABLE {quotedTable}";
            command.ExecuteNonQuery();
        }
    }

    [Fact]
    [BehavioralCoverage("EF10-DESIGN-COMPILED-MODEL-CODE-GENERATION", "Microsoft.EntityFrameworkCore.Scaffolding.ICompiledModelCodeGeneratorSelector.Select", "Microsoft.EntityFrameworkCore.Scaffolding.ICompiledModelCodeGenerator.GenerateModel", "Microsoft.EntityFrameworkCore.Scaffolding.CompiledModelCodeGenerationOptions.ContextType", "Microsoft.EntityFrameworkCore.Scaffolding.CompiledModelCodeGenerationOptions.ModelNamespace")]
    public void CompiledModelCodeGenerator_EmitsModelMetadataFiles()
    {
        var options = new DbContextOptionsBuilder();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        using var context = new ScaffoldingDesignContext(options.Options);
        var services = new ServiceCollection();
        services.AddEntityFrameworkDesignTimeServices();
        services.AddDbContextDesignTimeServices(context);
        var typeMappingSource = context.GetService<IRelationalTypeMappingSource>();
        services.AddSingleton<IRelationalTypeMappingSource>(typeMappingSource);
        services.AddSingleton<ITypeMappingSource>(typeMappingSource);
        new EntityFrameworkRelationalDesignServicesBuilder(services).TryAddCoreServices();
        using var serviceProvider = services.BuildServiceProvider();

        var generationOptions = new CompiledModelCodeGenerationOptions
        {
            ModelNamespace = "Conformance.Compiled",
            ContextType = typeof(ScaffoldingDesignContext),
            Language = "C#",
            UseNullableReferenceTypes = true
        };
        var generator = serviceProvider.GetRequiredService<ICompiledModelCodeGeneratorSelector>().Select(generationOptions);
        var files = generator.GenerateModel(context.GetService<IDesignTimeModel>().Model, generationOptions);

        Assert.NotEmpty(files);
        Assert.Contains(files, file => file.Code.Contains("ScaffoldingDesignContext", StringComparison.Ordinal));
        Assert.All(files, file => Assert.False(string.IsNullOrWhiteSpace(file.Path)));

        var trustedAssemblies = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))?
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries) ?? [];
        var loadedAssemblies = AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => !assembly.IsDynamic && !string.IsNullOrWhiteSpace(assembly.Location))
            .Select(assembly => assembly.Location);
        var references = trustedAssemblies.Concat(loadedAssemblies)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            $"GeneratedCompiledModel_{Guid.NewGuid():N}",
            files.Select(file => CSharpSyntaxTree.ParseText(file.Code, path: file.Path)),
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var assemblyStream = new MemoryStream();
        var emit = compilation.Emit(assemblyStream, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(emit.Success, string.Join(Environment.NewLine, emit.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));

        assemblyStream.Position = 0;
        var generatedAssembly = Assembly.Load(assemblyStream.ToArray());
        var generatedTypes = generatedAssembly.GetTypes();
        Assert.Contains(generatedTypes, type => type.Name.Contains("ScaffoldingDesignContextModel", StringComparison.Ordinal));
        const BindingFlags staticMembers = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        var compiledModel = generatedTypes
            .SelectMany(type => type.GetProperties(staticMembers))
            .Where(property => property.GetMethod?.IsStatic == true && typeof(IModel).IsAssignableFrom(property.PropertyType))
            .Select(property => property.GetValue(null))
            .OfType<IModel>()
            .FirstOrDefault();
        Assert.NotNull(compiledModel);
        Assert.Contains(compiledModel!.GetEntityTypes(), entityType => entityType.ClrType == typeof(ScaffoldingPost));
        Assert.Contains(compiledModel.GetEntityTypes(), entityType => entityType.ClrType == typeof(ScaffoldingTag));

        var runtimeOptions = new DbContextOptionsBuilder<ScaffoldingDesignContext>();
        ProviderTestRuntime.Adapter.Configure(runtimeOptions, ProviderTestRuntime.ConnectionString);
        runtimeOptions.UseModel(compiledModel);
        var title = $"Compiled model {Guid.NewGuid():N}";
        int postId;
        using (var write = new ScaffoldingDesignContext(runtimeOptions.Options))
        {
            write.Database.ExecuteSqlRaw(write.Database.GenerateCreateScript());
            var blog = new ScaffoldingBlog();
            var tag = new ScaffoldingTag();
            var post = new ScaffoldingPost { Title = title, Blog = blog };
            post.Tags.Add(tag);
            write.Posts.Add(post);
            Assert.True(write.SaveChanges() > 0);
            postId = post.Id;
        }

        using var verify = new ScaffoldingDesignContext(runtimeOptions.Options);
        var roundTripped = verify.Posts.AsNoTracking()
            .Include(post => post.Blog)
            .Include(post => post.Tags)
            .Single(post => post.Id == postId);
        Assert.Equal(title, roundTripped.Title);
        Assert.NotNull(roundTripped.Blog);
        Assert.Single(roundTripped.Tags);
    }

    [Fact]
    [BehavioralCoverage(
        "EF10-DESIGN-SCAFFOLDING-MODEL-HELPERS",
        "Microsoft.EntityFrameworkCore.ScaffoldingModelExtensions.GetDbSetName",
        "Microsoft.EntityFrameworkCore.ScaffoldingModelExtensions.IsHandledByConvention",
        "Microsoft.EntityFrameworkCore.ScaffoldingModelExtensions.IsHandledByDataAnnotations",
        "Microsoft.EntityFrameworkCore.ScaffoldingModelExtensions.IsSimpleManyToManyJoinEntityType",
        "Microsoft.EntityFrameworkCore.ScaffoldingModelExtensions.IsLeftNavigation",
        "Microsoft.EntityFrameworkCore.ScaffoldingModelExtensions.GetDataAnnotations",
        "Microsoft.EntityFrameworkCore.ScaffoldingModelExtensions.GetFluentApiCalls")]
    public void ScaffoldingModelExtensions_DescribeConfiguredModel()
    {
        var options = new DbContextOptionsBuilder();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        using var context = new ScaffoldingDesignContext(options.Options);
        var services = new ServiceCollection();
        services.AddEntityFrameworkDesignTimeServices();
        services.AddDbContextDesignTimeServices(context);
        var relationalTypeMappingSource = context.GetService<IRelationalTypeMappingSource>();
        services.AddSingleton<IRelationalTypeMappingSource>(relationalTypeMappingSource);
        services.AddSingleton<ITypeMappingSource>(relationalTypeMappingSource);
        new EntityFrameworkRelationalDesignServicesBuilder(services).TryAddCoreServices();
        using var serviceProvider = services.BuildServiceProvider();

        var annotationCodeGenerator = serviceProvider.GetRequiredService<IAnnotationCodeGenerator>();
        var model = context.GetService<IDesignTimeModel>().Model;
        var post = model.FindEntityType(typeof(ScaffoldingPost))!;
        var tag = model.FindEntityType(typeof(ScaffoldingTag))!;
        var skipNavigation = post.GetSkipNavigations().Single();
        var join = skipNavigation.JoinEntityType;
        var primaryKey = post.FindPrimaryKey()!;
        var title = post.FindProperty(nameof(ScaffoldingPost.Title))!;
        var index = post.GetIndexes().Single(candidate => candidate.Properties.Contains(title));
        var navigation = post.GetNavigations().Single(candidate => candidate.Name == nameof(ScaffoldingPost.Blog));

        Assert.Equal(nameof(ScaffoldingDesignContext.Posts), post.GetDbSetName());
        Assert.True(primaryKey.IsHandledByConvention());
        Assert.True(index.IsHandledByDataAnnotations(annotationCodeGenerator));
        Assert.True(join.IsSimpleManyToManyJoinEntityType());
        Assert.NotEqual(skipNavigation.IsLeftNavigation(), skipNavigation.Inverse.IsLeftNavigation());
        Assert.NotEmpty(post.GetDataAnnotations(annotationCodeGenerator));
        Assert.NotEmpty(title.GetDataAnnotations(annotationCodeGenerator));
        Assert.NotNull(navigation.GetDataAnnotations(annotationCodeGenerator));
        Assert.NotNull(skipNavigation.GetDataAnnotations(annotationCodeGenerator));
        AssertFluentApiFragment(model.GetFluentApiCalls(annotationCodeGenerator));
        AssertFluentApiFragment(post.GetFluentApiCalls(annotationCodeGenerator));
        AssertFluentApiFragment(primaryKey.GetFluentApiCalls(annotationCodeGenerator));
        Assert.Equal("IsUnique", index.GetFluentApiCalls(annotationCodeGenerator)!.Method);
        var titleFluentApi = title.GetFluentApiCalls(annotationCodeGenerator)!;
        Assert.Equal("IsRequired", titleFluentApi.Method);
        Assert.True(titleFluentApi.IsHandledByDataAnnotations);
        AssertFluentApiFragment(navigation.ForeignKey.GetFluentApiCalls(annotationCodeGenerator));
        AssertFluentApiFragment(tag.GetFluentApiCalls(annotationCodeGenerator));
        var sequence = model.GetSequences().FirstOrDefault(candidate => candidate.Name == "scaffolding_seq");
        if (sequence is not null)
        {
            AssertFluentApiFragment(sequence.GetFluentApiCalls(annotationCodeGenerator));
        }
    }

    private static void AssertFluentApiFragment(FluentApiCodeFragment? fragment)
    {
        if (fragment is not null)
        {
            Assert.False(string.IsNullOrWhiteSpace(fragment.Method));
            Assert.True(fragment.Arguments.Count > 0 || fragment.ChainedCall is not null);
        }
    }

    [Fact]
    [BehavioralCoverage(
        "EF10-DESIGN-MIGRATION-CODE-GENERATION",
        "Microsoft.EntityFrameworkCore.Migrations.Design.IMigrationsCodeGeneratorSelector.Select",
        "Microsoft.EntityFrameworkCore.Migrations.Design.IMigrationsCodeGenerator.GenerateMigration",
        "Microsoft.EntityFrameworkCore.Migrations.Design.IMigrationsCodeGenerator.GenerateMetadata",
        "Microsoft.EntityFrameworkCore.Migrations.Design.IMigrationsCodeGenerator.GenerateSnapshot",
        "Microsoft.EntityFrameworkCore.Migrations.Design.IMigrationsCodeGenerator.FileExtension",
        "Microsoft.EntityFrameworkCore.Migrations.Design.IMigrationsScaffolder.ScaffoldMigration",
        "Microsoft.EntityFrameworkCore.Migrations.Design.IMigrationsScaffolder Microsoft.EntityFrameworkCore.Migrations.Design.ScaffoldedMigration ScaffoldMigration(System.String migrationName, System.String rootNamespace, System.String subNamespace = null, System.String language = null, System.Boolean dryRun = false)",
        "Microsoft.EntityFrameworkCore.Migrations.Design.IMigrationsScaffolder.Save",
        "Microsoft.EntityFrameworkCore.Migrations.Design.MigrationFiles..ctor",
        "Microsoft.EntityFrameworkCore.Migrations.Design.MigrationFiles.Migration",
        "Microsoft.EntityFrameworkCore.Migrations.Design.ScaffoldedMigration.FileExtension",
        "Microsoft.EntityFrameworkCore.Migrations.Design.ScaffoldedMigration.PreviousMigrationId",
        "Microsoft.EntityFrameworkCore.Migrations.Design.ScaffoldedMigration.MigrationCode",
        "Microsoft.EntityFrameworkCore.Migrations.Design.ScaffoldedMigration.MigrationId",
        "Microsoft.EntityFrameworkCore.Migrations.Design.ScaffoldedMigration.MetadataCode",
        "Microsoft.EntityFrameworkCore.Migrations.Design.ScaffoldedMigration.MigrationSubNamespace",
        "Microsoft.EntityFrameworkCore.Migrations.Design.ScaffoldedMigration.SnapshotCode",
        "Microsoft.EntityFrameworkCore.Migrations.Design.ScaffoldedMigration.SnapshotName",
        "Microsoft.EntityFrameworkCore.Migrations.Design.ScaffoldedMigration.SnapshotSubnamespace",
        "Microsoft.EntityFrameworkCore.Migrations.Design.CSharpMigrationsGenerator.Language",
        "Microsoft.EntityFrameworkCore.Migrations.Design.CSharpMigrationsGenerator.FileExtension",
        "Microsoft.EntityFrameworkCore.Migrations.Design.CSharpMigrationsGenerator.GenerateMigration",
        "Microsoft.EntityFrameworkCore.Migrations.Design.CSharpMigrationsGenerator.GenerateMetadata",
        "Microsoft.EntityFrameworkCore.Migrations.Design.CSharpMigrationsGenerator.GenerateSnapshot",
        "Microsoft.EntityFrameworkCore.Migrations.Design.MigrationsCodeGenerator.GenerateMigration",
        "Microsoft.EntityFrameworkCore.Migrations.Design.MigrationsCodeGenerator.GenerateMetadata",
        "Microsoft.EntityFrameworkCore.Migrations.Design.MigrationsCodeGenerator.GenerateSnapshot",
        "Microsoft.EntityFrameworkCore.Migrations.Design.MigrationsCodeGenerator.FileExtension",
        "Microsoft.EntityFrameworkCore.Migrations.Design.MigrationsCodeGenerator.Language",
        "Microsoft.EntityFrameworkCore.Migrations.Design.MigrationsScaffolder.ScaffoldMigration",
        "Microsoft.EntityFrameworkCore.Migrations.Design.MigrationsScaffolder Microsoft.EntityFrameworkCore.Migrations.Design.ScaffoldedMigration ScaffoldMigration(System.String migrationName, System.String rootNamespace, System.String subNamespace = null, System.String language = null, System.Boolean dryRun = false)",
        "Microsoft.EntityFrameworkCore.Migrations.Design.MigrationsScaffolder.Save",
        "Microsoft.EntityFrameworkCore.Migrations.Design.CSharpMigrationOperationGenerator.Generate",
        "Microsoft.EntityFrameworkCore.Migrations.Design.CSharpSnapshotGenerator.Generate",
        "Microsoft.EntityFrameworkCore.Migrations.Design.MigrationFiles.MigrationFile",
        "Microsoft.EntityFrameworkCore.Migrations.Design.MigrationFiles.MetadataFile",
        "Microsoft.EntityFrameworkCore.Migrations.Design.MigrationFiles.SnapshotFile",
        "Microsoft.EntityFrameworkCore.Migrations.Design.ICSharpMigrationOperationGenerator.Generate",
        "Microsoft.EntityFrameworkCore.Migrations.Design.ICSharpSnapshotGenerator.Generate")]
    public void CSharpMigrationCodeGenerator_EmitsDeclaredOperation()
    {
        var services = new ServiceCollection();
        services.AddEntityFrameworkDesignTimeServices();
        using var context = ProviderTestRuntime.CreateContext();
        services.AddDbContextDesignTimeServices(context);
        var relationalTypeMappingSource = context.GetService<IRelationalTypeMappingSource>();
        services.AddSingleton<IRelationalTypeMappingSource>(relationalTypeMappingSource);
        services.AddSingleton<ITypeMappingSource>(relationalTypeMappingSource);
        new EntityFrameworkRelationalDesignServicesBuilder(services).TryAddCoreServices();
        using var serviceProvider = services.BuildServiceProvider();

        var generator = serviceProvider
            .GetRequiredService<IMigrationsCodeGeneratorSelector>()
            .Select("C#");
        var csharpGenerator = Assert.IsType<CSharpMigrationsGenerator>(generator);
        var baseGenerator = Assert.IsAssignableFrom<MigrationsCodeGenerator>(csharpGenerator);
        var designModel = context.GetService<IDesignTimeModel>().Model;
        var operation = new AddColumnOperation
        {
            Schema = "public",
            Table = "people",
            Name = "age",
            ClrType = typeof(int),
            ColumnType = "integer",
            IsNullable = false
        };

        var generated = generator.GenerateMigration(
            "Example.Migrations",
            "AddPersonAge",
            [operation],
            Array.Empty<MigrationOperation>());
        Assert.Equal(generated, baseGenerator.GenerateMigration(
            "Example.Migrations",
            "AddPersonAge",
            [operation],
            Array.Empty<MigrationOperation>()));
        var metadata = generator.GenerateMetadata(
            "Example.Migrations",
            typeof(ConformanceDbContext),
            "AddPersonAge",
            "202610300001_AddPersonAge",
            designModel);
        Assert.Equal(metadata, baseGenerator.GenerateMetadata(
            "Example.Migrations",
            typeof(ConformanceDbContext),
            "AddPersonAge",
            "202610300001_AddPersonAge",
            designModel));
        var snapshot = generator.GenerateSnapshot(
            "Example.Migrations",
            typeof(ConformanceDbContext),
            "ConformanceContextModelSnapshot",
            designModel);
        Assert.Equal(snapshot, baseGenerator.GenerateSnapshot(
            "Example.Migrations",
            typeof(ConformanceDbContext),
            "ConformanceContextModelSnapshot",
            designModel));
        var scaffoldedMigration = serviceProvider.GetRequiredService<IMigrationsScaffolder>()
            .ScaffoldMigration("ConformanceInitial", "Example.Migrations", language: "C#", dryRun: true);
        var scaffolder = Assert.IsType<MigrationsScaffolder>(serviceProvider.GetRequiredService<IMigrationsScaffolder>());
        var overloadScaffold = scaffolder.ScaffoldMigration("ConformanceOverload", "Example.Migrations", "ExplicitSubnamespace");
        var projectDirectory = Path.Combine(Path.GetTempPath(), $"ef10-design-{Guid.NewGuid():N}");
        var savedFiles = scaffolder.Save(projectDirectory, scaffoldedMigration, "Migrations", dryRun: true);
        var operationBuilder = new IndentedStringBuilder();
        var operationGenerator = Assert.IsType<CSharpMigrationOperationGenerator>(
            serviceProvider.GetRequiredService<ICSharpMigrationOperationGenerator>());
        operationGenerator.Generate("migrationBuilder", [operation], operationBuilder);
        var snapshotBuilder = new IndentedStringBuilder();
        var snapshotGenerator = Assert.IsType<CSharpSnapshotGenerator>(
            serviceProvider.GetRequiredService<ICSharpSnapshotGenerator>());
        snapshotGenerator.Generate("modelBuilder", designModel, snapshotBuilder);

        Assert.Equal(".cs", generator.FileExtension);
        Assert.Equal("C#", csharpGenerator.Language);
        Assert.Equal(".cs", csharpGenerator.FileExtension);
        Assert.Equal("C#", baseGenerator.Language);
        Assert.Equal(".cs", baseGenerator.FileExtension);
        Assert.Contains("AddColumn<int>", generated, StringComparison.Ordinal);
        Assert.Contains("name: \"age\"", generated, StringComparison.Ordinal);
        Assert.Contains("table: \"people\"", generated, StringComparison.Ordinal);
        Assert.Contains("type: \"integer\"", generated, StringComparison.Ordinal);
        Assert.Contains("AddPersonAge", metadata, StringComparison.Ordinal);
        Assert.Contains("ConformanceContextModelSnapshot", snapshot, StringComparison.Ordinal);
        Assert.Contains("ef10conformancepeople", snapshot, StringComparison.Ordinal);
        Assert.Contains("CreateTable", scaffoldedMigration.MigrationCode, StringComparison.Ordinal);
        Assert.Contains("ef10conformancepeople", scaffoldedMigration.MigrationCode, StringComparison.Ordinal);
        Assert.Equal(".cs", scaffoldedMigration.FileExtension);
        Assert.Contains("ConformanceInitial", scaffoldedMigration.MigrationId, StringComparison.Ordinal);
        Assert.Contains("ConformanceInitial", scaffoldedMigration.MetadataCode, StringComparison.Ordinal);
        Assert.Contains("ModelSnapshot", scaffoldedMigration.SnapshotCode, StringComparison.Ordinal);
        Assert.Contains("CreateTable", overloadScaffold.MigrationCode, StringComparison.Ordinal);
        Assert.Equal("ExplicitSubnamespace", overloadScaffold.MigrationSubNamespace);
        Assert.Equal(context.Database.GetMigrations().LastOrDefault(), scaffoldedMigration.PreviousMigrationId);
        Assert.Contains("ConformanceDb", scaffoldedMigration.MigrationSubNamespace, StringComparison.Ordinal);
        Assert.Equal("ConformanceDbContextModelSnapshot", scaffoldedMigration.SnapshotName);
        Assert.Contains("ConformanceDb", scaffoldedMigration.SnapshotSubnamespace, StringComparison.Ordinal);
        Assert.EndsWith(".cs", savedFiles.MigrationFile, StringComparison.Ordinal);
        Assert.EndsWith(".Designer.cs", savedFiles.MetadataFile, StringComparison.Ordinal);
        Assert.EndsWith("ModelSnapshot.cs", savedFiles.SnapshotFile, StringComparison.Ordinal);
        Assert.Same(scaffoldedMigration, savedFiles.Migration);
        Assert.False(Directory.Exists(projectDirectory));
        Assert.Contains("AddColumn<int>", operationBuilder.ToString(), StringComparison.Ordinal);
        Assert.Contains("ef10conformancepeople", snapshotBuilder.ToString(), StringComparison.Ordinal);
    }
}

public sealed class ScaffoldingDesignContext(DbContextOptions options) : DbContext(options)
{
    public static string TableSuffix { get; } = Guid.NewGuid().ToString("N");

    public DbSet<ScaffoldingPost> Posts => Set<ScaffoldingPost>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ScaffoldingBlog>().ToTable($"ef10_compiled_blog_{TableSuffix}");
        modelBuilder.Entity<ScaffoldingPost>()
            .ToTable($"ef10_compiled_post_{TableSuffix}")
            .HasAnnotation("Scaffolding:DbSetName", nameof(Posts));
        modelBuilder.Entity<ScaffoldingTag>().ToTable($"ef10_compiled_tag_{TableSuffix}");
        modelBuilder.Entity<ScaffoldingBlog>().HasMany(blog => blog.Posts).WithOne(post => post.Blog);
        modelBuilder.Entity<ScaffoldingPost>()
            .HasIndex(post => post.Title)
            .IsUnique();
        modelBuilder.Entity<ScaffoldingPost>().HasMany(post => post.Tags).WithMany(tag => tag.Posts);
    }
}

public sealed class ScaffoldingBlog
{
    public int Id { get; set; }

    public ICollection<ScaffoldingPost> Posts { get; set; } = new List<ScaffoldingPost>();
}

public sealed class ScaffoldingPost
{
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public int BlogId { get; set; }

    public ScaffoldingBlog Blog { get; set; } = null!;

    public ICollection<ScaffoldingTag> Tags { get; set; } = new List<ScaffoldingTag>();
}

public sealed class ScaffoldingTag
{
    public int Id { get; set; }

    public ICollection<ScaffoldingPost> Posts { get; set; } = new List<ScaffoldingPost>();
}

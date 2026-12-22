using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Infrastructure;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class OwnedAttributeTests
{
    [Fact]
    [BehavioralCoverage("EF10-CONVENTION-BUILDERS-RELATIONAL", "Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder ToTable(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder entityTypeBuilder, System.String name, System.String schema)", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionEntityTypeBuilder ToTable(Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionEntityTypeBuilder entityTypeBuilder, System.String name, System.Boolean fromDataAnnotation = false)", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionEntityTypeBuilder ToTable(Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionEntityTypeBuilder entityTypeBuilder, System.String name, System.String schema, System.Boolean fromDataAnnotation = false)", "Microsoft.EntityFrameworkCore.RelationalIndexBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionIndexBuilder HasDatabaseName(Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionIndexBuilder indexBuilder, System.String name, System.Boolean fromDataAnnotation = false)", "Microsoft.EntityFrameworkCore.RelationalIndexBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionIndexBuilder HasFilter(Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionIndexBuilder indexBuilder, System.String sql, System.Boolean fromDataAnnotation = false)", "Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionPropertyBuilder HasColumnName(Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionPropertyBuilder propertyBuilder, System.String name, System.Boolean fromDataAnnotation = false)", "Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionPropertyBuilder HasColumnName(Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionPropertyBuilder propertyBuilder, System.String name, in Microsoft.EntityFrameworkCore.Metadata.StoreObjectIdentifier storeObject, System.Boolean fromDataAnnotation = false)", "Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionPropertyBuilder HasDefaultValue(Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionPropertyBuilder propertyBuilder, System.Object value, System.Boolean fromDataAnnotation = false)", "Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionPropertyBuilder HasComment(Microsoft.EntityFrameworkCore.Metadata.Builders.IConventionPropertyBuilder propertyBuilder, System.String comment, System.Boolean fromDataAnnotation = false)", "Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasComment(Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder propertyBuilder, System.String comment)")]
    public void ConventionBuilderExtensions_SetRelationalMetadata()
    {
        ProviderTestRuntime.RequireCapability("schemas");
        var options = new DbContextOptionsBuilder<ConventionBuilderProbeContext>();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        using var context = new ConventionBuilderProbeContext(options.Options);
        var model = context.Model;
        var entity = model.FindEntityType(typeof(ConventionBuilderProbe))!;
        Assert.Equal("ef10conformance_conventionprobe", entity.GetTableName());
        Assert.Equal("probe", entity.GetSchema());
        var label = entity.FindProperty(nameof(ConventionBuilderProbe.Label))!;
        Assert.Equal("label_name", label.GetColumnName(StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema())));
        Assert.Equal("Fluent label comment", ConventionBuilderProbeConvention.LabelComment);
        Assert.Equal("label default", ConventionBuilderProbeConvention.LabelDefault);
        var index = Assert.Single(entity.GetIndexes());
        Assert.Equal("ix_convention_label", index.GetDatabaseName());
        Assert.Equal("label_name <> ''", index.GetFilter());
    }

    [Fact]
    [CapabilityRequirement("json-mapping")]
    [BehavioralCoverage("EF10-OWNED-JSON-GENERIC-DEFAULT-COLUMN", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder<TOwnerEntity, TDependentEntity> ToJson<TOwnerEntity, TDependentEntity>(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder<TOwnerEntity, TDependentEntity> builder) where TOwnerEntity : class where TDependentEntity : class")]
    public void GenericOwnedJson_UsesDefaultContainerColumnName()
    {
        ProviderTestRuntime.RequireCapability("json-mapping");
        var options = new DbContextOptionsBuilder<ConformanceDbContext>();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        using var context = new ConformanceDbContext(options.Options);
        var model = context.Model;
        var genericJsonEntity = model.GetEntityTypes().Single(entityType =>
            entityType.FindOwnership()?.PrincipalToDependent?.Name == nameof(OwnedAttributeRecord.GenericJsonValue));
        Assert.Equal(nameof(OwnedAttributeRecord.GenericJsonValue), genericJsonEntity.GetContainerColumnName());
    }

    [Fact]
    [BehavioralCoverage("EF10-OWNED-ATTRIBUTE-ASYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder OwnsOne(System.Type ownedType, System.String navigationName)", "Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder OwnsOne(System.String ownedTypeName, System.String navigationName)", "Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder OwnsOne(System.String ownedTypeName, System.Type ownedType, System.String navigationName)", "Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder OwnsOne(System.String ownedTypeName, System.String navigationName, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder> buildAction)", "Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder OwnsOne(System.Type ownedType, System.String navigationName, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder> buildAction)", "Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder OwnsOne(System.String ownedTypeName, System.Type ownedType, System.String navigationName, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder> buildAction)", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ToTable(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ownedNavigationBuilder, System.String name, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationTableBuilder> buildAction)", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ToTable(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ownedNavigationBuilder, System.String name)", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ToJson(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder builder)", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ToTable(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ownedNavigationBuilder, System.String name, System.String schema)", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ToTable(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ownedNavigationBuilder, System.String name, System.String schema, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationTableBuilder> buildAction)", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder<TOwnerEntity, TDependentEntity> ToTable<TOwnerEntity, TDependentEntity>(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder<TOwnerEntity, TDependentEntity> ownedNavigationBuilder, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity>> buildAction) where TOwnerEntity : class where TDependentEntity : class", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder<TOwnerEntity, TDependentEntity> ToTable<TOwnerEntity, TDependentEntity>(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder<TOwnerEntity, TDependentEntity> ownedNavigationBuilder, System.String name) where TOwnerEntity : class where TDependentEntity : class", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder<TOwnerEntity, TDependentEntity> ToTable<TOwnerEntity, TDependentEntity>(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder<TOwnerEntity, TDependentEntity> ownedNavigationBuilder, System.String name, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity>> buildAction) where TOwnerEntity : class where TDependentEntity : class", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder<TOwnerEntity, TDependentEntity> ToTable<TOwnerEntity, TDependentEntity>(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder<TOwnerEntity, TDependentEntity> ownedNavigationBuilder, System.String name, System.String schema) where TOwnerEntity : class where TDependentEntity : class", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder<TOwnerEntity, TDependentEntity> ToTable<TOwnerEntity, TDependentEntity>(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder<TOwnerEntity, TDependentEntity> ownedNavigationBuilder, System.String name, System.String schema, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationTableBuilder<TOwnerEntity, TDependentEntity>> buildAction) where TOwnerEntity : class where TDependentEntity : class", "Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ToJson(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder builder)", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ToJson(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder builder, System.String jsonColumnName)", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder<TOwnerEntity, TDependentEntity> ToJson<TOwnerEntity, TDependentEntity>(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder<TOwnerEntity, TDependentEntity> builder) where TOwnerEntity : class where TDependentEntity : class", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task OwnedAttribute_PersistsAndQueriesOwnedValuesAsynchronously()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var expected = CreateRecord("async-owned", 41);
        await using (var write = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(write, TestContext.Current.CancellationToken);
            write.OwnedAttributeRecords.Add(expected);
                Assert.Equal(7, await write.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        await using var verify = ProviderTestRuntime.CreateContext();
        var actual = await verify.OwnedAttributeRecords.AsNoTracking()
            .Where(record => record.Id == expected.Id && record.Value.Label == expected.Value.Label)
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(expected.Value.Label, actual.Value.Label);
        Assert.Equal(expected.Value.Rank, actual.Value.Rank);
        Assert.Equal(expected.Value.Details.Code, actual.Value.Details.Code);
        Assert.Equal(expected.JsonValue.Label, actual.JsonValue.Label);
    }

    [Fact]
    [BehavioralCoverage("EF10-OWNED-ATTRIBUTE-SYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder OwnsOne(System.Type ownedType, System.String navigationName)", "Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder OwnsOne(System.String ownedTypeName, System.String navigationName)", "Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder OwnsOne(System.String ownedTypeName, System.Type ownedType, System.String navigationName)", "Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder OwnsOne(System.String ownedTypeName, System.String navigationName, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder> buildAction)", "Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder OwnsOne(System.Type ownedType, System.String navigationName, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder> buildAction)", "Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder OwnsOne(System.String ownedTypeName, System.Type ownedType, System.String navigationName, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder> buildAction)", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ToTable(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ownedNavigationBuilder, System.String name, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationTableBuilder> buildAction)", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ToTable(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ownedNavigationBuilder, System.String name)", "Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ToTable(Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationBuilder ownedNavigationBuilder, System.Action<Microsoft.EntityFrameworkCore.Metadata.Builders.OwnedNavigationTableBuilder> buildAction)", "class Microsoft.EntityFrameworkCore.OwnedAttribute", "Microsoft.EntityFrameworkCore.OwnedAttribute .ctor()", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges", "System.Linq.Queryable.Single")]
    public async Task OwnedAttribute_PersistsAndQueriesOwnedValuesSynchronously()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var expected = CreateRecord("sync-owned", 73);
        await using (var write = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(write, TestContext.Current.CancellationToken);
            write.OwnedAttributeRecords.Add(expected);
                Assert.Equal(7, write.SaveChanges());
        }

        await using var verify = ProviderTestRuntime.CreateContext();
        var actual = verify.OwnedAttributeRecords.AsNoTracking()
            .Where(record => record.Id == expected.Id && record.Value.Label == expected.Value.Label)
            .Single();
        Assert.Equal(expected.Value.Label, actual.Value.Label);
        Assert.Equal(expected.Value.Rank, actual.Value.Rank);
        Assert.Equal(expected.Value.Details.Code, actual.Value.Details.Code);
    }

    private static OwnedAttributeRecord CreateRecord(string label, int rank) => new()
    {
        Id = Guid.NewGuid(),
        Value = new OwnedAttributeValue { Label = label, Rank = rank, Details = new OwnedAttributeDetails { Code = $"{label}-{rank}" } },
        JsonValue = new OwnedAttributeValue { Label = $"{label}-json" }
    };
}

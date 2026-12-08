using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
public sealed class ModelBuilderOverloadTests
{
    [Fact]
    [BehavioralCoverage("EF10-MODEL-NAMED-COMPOSITE-INDEX",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasConversion<TConversion, TComparer>() where TComparer : Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasConversion<TConversion, TComparer, TProviderComparer>() where TComparer : Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer where TProviderComparer : Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasConversion(System.Type conversionType, System.Type comparerType)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasConversion(System.Type conversionType, System.Type comparerType, System.Type providerComparerType)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion(Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter converter)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion<TConversion>(Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion<TConversion>(Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer providerComparer)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion(Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter converter, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion(Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter converter, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer providerComparer)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion<TConversion, TComparer>() where TComparer : Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion<TConversion, TComparer, TProviderComparer>() where TComparer : Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer where TProviderComparer : Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion(System.Type conversionType, System.Type comparerType)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion(System.Type conversionType, System.Type comparerType, System.Type providerComparerType)")]
    public void ConversionComparerTypeOverloadsProduceProviderTypeMappings()
    {
        using var context = ProviderTestRuntime.CreateContext();
        var entity = context.Model.FindEntityType(typeof(ScalarRecord))!;
        foreach (var name in new[]
                 {
                     nameof(ScalarRecord.GenericComparerTypeAmount), nameof(ScalarRecord.GenericProviderComparerTypeAmount),
                     nameof(ScalarRecord.RuntimeComparerTypesAmount), nameof(ScalarRecord.RuntimeProviderComparerTypesAmount),
                     nameof(ScalarRecord.TypedInstanceConverterAmount), nameof(ScalarRecord.TypedGenericComparerAmount),
                     nameof(ScalarRecord.TypedGenericProviderComparerAmount), nameof(ScalarRecord.TypedRuntimeComparerTypesAmount),
                     nameof(ScalarRecord.TypedRuntimeProviderComparerTypesAmount)
                 })
        {
            Assert.Equal(typeof(string), entity.FindProperty(name)!.GetTypeMapping().Converter!.ProviderClrType);
        }
    }

    [Fact]
    [BehavioralCoverage("EF10-MODEL-NAMED-COMPOSITE-INDEX",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasConversion(System.Type conversionType)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasConversion(Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter converter)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasConversion<TConversion>(Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasConversion<TConversion>(Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer providerComparer)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasConversion(System.Type conversionType, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasConversion(System.Type conversionType, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer providerComparer)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasConversion(Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter converter, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasConversion(Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter converter, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer providerComparer)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion<TProvider>(Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<TProperty, TProvider> converter, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion<TProvider>(Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<TProperty, TProvider> converter, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer providerComparer)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion(System.Type conversionType, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion(System.Type conversionType, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer providerComparer)")]
    public void NonGenericConversionBuilderOverloadsProduceProviderTypeMappings()
    {
        using var context = ProviderTestRuntime.CreateContext();
        var entity = context.Model.FindEntityType(typeof(ScalarRecord))!;
        Assert.Equal(typeof(string), entity.FindProperty(nameof(ScalarRecord.TypeConverterAmount))!.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal(typeof(string), entity.FindProperty(nameof(ScalarRecord.InstanceConverterAmount))!.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal(typeof(string), entity.FindProperty(nameof(ScalarRecord.ComparerConverterAmount))!.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal(typeof(string), entity.FindProperty(nameof(ScalarRecord.ProviderComparerConverterAmount))!.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal(typeof(string), entity.FindProperty(nameof(ScalarRecord.TypeComparerConverterAmount))!.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal(typeof(string), entity.FindProperty(nameof(ScalarRecord.TypeProviderComparerConverterAmount))!.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal(typeof(string), entity.FindProperty(nameof(ScalarRecord.InstanceComparerConverterAmount))!.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal(typeof(string), entity.FindProperty(nameof(ScalarRecord.InstanceProviderComparerConverterAmount))!.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal(typeof(string), entity.FindProperty(nameof(ScalarRecord.TypedComparerConverterAmount))!.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal(typeof(string), entity.FindProperty(nameof(ScalarRecord.TypedProviderComparerConverterAmount))!.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal(typeof(string), entity.FindProperty(nameof(ScalarRecord.TypedTypeComparerConverterAmount))!.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Equal(typeof(string), entity.FindProperty(nameof(ScalarRecord.TypedTypeProviderComparerConverterAmount))!.GetTypeMapping().Converter!.ProviderClrType);
    }

    [Fact]
    [BehavioralCoverage("EF10-MODEL-NAMED-COMPOSITE-INDEX",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion(System.Type providerClrType)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion<TProvider>(System.Linq.Expressions.Expression<System.Func<TProperty, TProvider>> convertToProviderExpression, System.Linq.Expressions.Expression<System.Func<TProvider, TProperty>> convertFromProviderExpression)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion<TProvider>(Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<TProperty, TProvider> converter)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasConversion(Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter converter)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion<TProvider>(System.Linq.Expressions.Expression<System.Func<TProperty, TProvider>> convertToProviderExpression, System.Linq.Expressions.Expression<System.Func<TProvider, TProperty>> convertFromProviderExpression, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer)",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<TProperty> HasConversion<TProvider>(System.Linq.Expressions.Expression<System.Func<TProperty, TProvider>> convertToProviderExpression, System.Linq.Expressions.Expression<System.Func<TProvider, TProperty>> convertFromProviderExpression, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer valueComparer, Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer providerComparer)")]
    public void TypedConversionBuilderOverloadsProduceProviderTypeMappings()
    {
        using var context = ProviderTestRuntime.CreateContext();
        var entity = context.Model.FindEntityType(typeof(ScalarRecord))!;
        foreach (var name in new[]
                 {
                     nameof(ScalarRecord.TypeConvertedAmount), nameof(ScalarRecord.ExpressionConvertedAmount),
                     nameof(ScalarRecord.ConverterConvertedAmount), nameof(ScalarRecord.NonGenericConvertedAmount),
                     nameof(ScalarRecord.ComparerConvertedAmount), nameof(ScalarRecord.ProviderComparerConvertedAmount)
                 })
        {
            Assert.Equal(typeof(string), entity.FindProperty(name)!.GetTypeMapping().Converter!.ProviderClrType);
        }
    }

    [Fact]
    [BehavioralCoverage("EF10-MODEL-NAMED-COMPOSITE-INDEX",
        "Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder HasConversion<TConversion>()")]
    public void GenericConversionBuilderOverloadAppearsInModelMetadata()
    {
        using var context = ProviderTestRuntime.CreateContext();
        var property = context.Model.FindEntityType(typeof(ScalarRecord))!
            .FindProperty(nameof(ScalarRecord.Mood))!;

        Assert.Equal(typeof(string), property.GetTypeMapping().Converter!.ProviderClrType);
    }
}

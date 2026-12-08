using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;

namespace pengdows.efcore.adonet.duckdb;

internal sealed record DuckDbStructFieldInfo(
    string StructColumnName,
    IReadOnlyList<string> NestedFieldNames,
    string LeafFieldName,
    string EfColumnName,
    string? StoreType,
    bool IsNullable,
    Type StructClrType,
    bool IsRootNullable);

internal sealed class DuckDbStructConventionPlugin : IConventionSetPlugin
{
    public ConventionSet ModifyConventions(ConventionSet conventionSet)
    {
        conventionSet.ModelFinalizingConventions.Add(new DuckDbStructFieldConvention());
        return conventionSet;
    }
}

internal sealed class DuckDbStructFieldConvention : IModelFinalizingConvention
{
    private const string UseStructMappingAnnotation = "AdoNet:DuckDB:UseStructMapping";
    private const string StructColumnNameAnnotation = "AdoNet:DuckDB:StructColumnName";
    private const string StructFieldNameAnnotation = "AdoNet:DuckDB:StructFieldName";
    private const string StructFieldAnnotation = "AdoNet:DuckDB:StructField";

    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
        {
            foreach (var complexProperty in entityType.GetComplexProperties())
            {
                var memberInfo = complexProperty.PropertyInfo ?? entityType.ClrType.GetProperty(complexProperty.Name);
                if (complexProperty.FindAnnotation(UseStructMappingAnnotation)?.Value is true
                    || memberInfo?.IsDefined(typeof(UseStructMappingAttribute), inherit: true) == true)
                {
                    var rootColumn = complexProperty.FindAnnotation(StructColumnNameAnnotation)?.Value as string
                        ?? complexProperty.Name;
                    AddFields(complexProperty.ComplexType, rootColumn, [], complexProperty.ComplexType.ClrType, complexProperty.IsNullable);
                }
            }
        }
    }

    private static void AddFields(
        IConventionComplexType complexType,
        string rootColumn,
        IReadOnlyList<string> nestedPath,
        Type structClrType,
        bool isRootNullable)
    {
        foreach (var property in complexType.GetProperties())
        {
            property.SetAnnotation(StructFieldAnnotation, new DuckDbStructFieldInfo(
                rootColumn,
                nestedPath,
                property.FindAnnotation(StructFieldNameAnnotation)?.Value as string ?? ToCamelCase(property.Name),
                property.GetColumnName() ?? property.Name,
                property.GetColumnType(),
                property.IsNullable,
                structClrType,
                isRootNullable));
        }

        foreach (var child in complexType.GetComplexProperties())
        {
            var fieldName = child.FindAnnotation(StructFieldNameAnnotation)?.Value as string ?? ToCamelCase(child.Name);
            AddFields(child.ComplexType, rootColumn, nestedPath.Append(fieldName).ToArray(), structClrType, isRootNullable);
        }
    }

    private static string ToCamelCase(string name)
        => name.Length == 0 || !char.IsUpper(name[0])
            ? name
            : char.ToLowerInvariant(name[0]) + name[1..];
}

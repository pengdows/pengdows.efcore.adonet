using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace pengdows.efcore.adonet.duckdb;

/// <summary>Configures an EF complex property to be stored as one native DuckDB STRUCT column.</summary>
public static class DuckDbStructMappingExtensions
{
    private const string UseStructMappingAnnotation = "AdoNet:DuckDB:UseStructMapping";
    private const string StructColumnNameAnnotation = "AdoNet:DuckDB:StructColumnName";
    private const string StructFieldNameAnnotation = "AdoNet:DuckDB:StructFieldName";

    /// <summary>Opts a complex property into native DuckDB STRUCT storage.</summary>
    /// <param name="propertyBuilder">The complex property to map.</param>
    /// <param name="structColumnName">An optional physical name for the STRUCT column.</param>
    /// <returns>The same builder, for further configuration.</returns>
    public static ComplexPropertyBuilder UseStructMapping(
        this ComplexPropertyBuilder propertyBuilder,
        string? structColumnName = null)
    {
        ArgumentNullException.ThrowIfNull(propertyBuilder);
        if (structColumnName is not null)
        {
            ValidateName(structColumnName, nameof(structColumnName));
            propertyBuilder.Metadata.SetAnnotation(StructColumnNameAnnotation, structColumnName);
        }

        propertyBuilder.Metadata.SetAnnotation(UseStructMappingAnnotation, true);
        return propertyBuilder;
    }

    /// <summary>Opts a complex property into native DuckDB STRUCT storage.</summary>
    /// <typeparam name="TComplex">The complex CLR type.</typeparam>
    /// <param name="propertyBuilder">The complex property to map.</param>
    /// <param name="structColumnName">An optional physical name for the STRUCT column.</param>
    /// <returns>The same builder, for further configuration.</returns>
    public static ComplexPropertyBuilder<TComplex> UseStructMapping<TComplex>(
        this ComplexPropertyBuilder<TComplex> propertyBuilder,
        string? structColumnName = null)
        where TComplex : class
    {
        ArgumentNullException.ThrowIfNull(propertyBuilder);
        UseStructMapping((ComplexPropertyBuilder)propertyBuilder, structColumnName);
        return propertyBuilder;
    }

    /// <summary>Sets the physical field name for a scalar property inside a native DuckDB STRUCT.</summary>
    public static PropertyBuilder<TProperty> HasStructFieldName<TProperty>(
        this PropertyBuilder<TProperty> propertyBuilder,
        string fieldName)
    {
        ArgumentNullException.ThrowIfNull(propertyBuilder);
        ValidateName(fieldName, nameof(fieldName));
        propertyBuilder.Metadata.SetAnnotation(StructFieldNameAnnotation, fieldName);
        UpdateLeafFieldName(propertyBuilder.Metadata, fieldName);
        return propertyBuilder;
    }

    /// <summary>Sets the physical field name for a scalar property inside a native DuckDB STRUCT.</summary>
    public static PropertyBuilder HasStructFieldName(this PropertyBuilder propertyBuilder, string fieldName)
    {
        ArgumentNullException.ThrowIfNull(propertyBuilder);
        ValidateName(fieldName, nameof(fieldName));
        propertyBuilder.Metadata.SetAnnotation(StructFieldNameAnnotation, fieldName);
        return propertyBuilder;
    }

    /// <summary>Sets the physical field name for a complex-type scalar property inside a native DuckDB STRUCT.</summary>
    public static ComplexTypePropertyBuilder<TProperty> HasStructFieldName<TProperty>(
        this ComplexTypePropertyBuilder<TProperty> propertyBuilder,
        string fieldName)
    {
        ArgumentNullException.ThrowIfNull(propertyBuilder);
        ValidateName(fieldName, nameof(fieldName));
        propertyBuilder.Metadata.SetAnnotation(StructFieldNameAnnotation, fieldName);
        return propertyBuilder;
    }

    /// <summary>Sets the physical field name for a nested complex property inside a native DuckDB STRUCT.</summary>
    public static ComplexPropertyBuilder HasStructFieldName(this ComplexPropertyBuilder propertyBuilder, string fieldName)
    {
        ArgumentNullException.ThrowIfNull(propertyBuilder);
        ValidateName(fieldName, nameof(fieldName));
        propertyBuilder.Metadata.SetAnnotation(StructFieldNameAnnotation, fieldName);
        return propertyBuilder;
    }

    /// <summary>Maps a scalar property to a field inside a physical DuckDB STRUCT column.</summary>
    public static PropertyBuilder<TProperty> HasStructField<TProperty>(
        this PropertyBuilder<TProperty> propertyBuilder,
        string structColumnName,
        params string[] nestedFieldNames)
    {
        ArgumentNullException.ThrowIfNull(propertyBuilder);
        ConfigureStructField(propertyBuilder.Metadata, structColumnName, nestedFieldNames);
        return propertyBuilder;
    }

    /// <summary>Maps a complex-type scalar property to a field inside a physical DuckDB STRUCT column.</summary>
    public static ComplexTypePropertyBuilder<TProperty> HasStructField<TProperty>(
        this ComplexTypePropertyBuilder<TProperty> propertyBuilder,
        string structColumnName,
        params string[] nestedFieldNames)
    {
        ArgumentNullException.ThrowIfNull(propertyBuilder);
        ConfigureStructField(propertyBuilder.Metadata, structColumnName, nestedFieldNames);
        return propertyBuilder;
    }

    /// <inheritdoc cref="HasStructFieldName(ComplexPropertyBuilder, string)" />
    public static ComplexPropertyBuilder<TComplex> HasStructFieldName<TComplex>(
        this ComplexPropertyBuilder<TComplex> propertyBuilder,
        string fieldName)
        where TComplex : class
    {
        ArgumentNullException.ThrowIfNull(propertyBuilder);
        ValidateName(fieldName, nameof(fieldName));
        propertyBuilder.Metadata.SetAnnotation(StructFieldNameAnnotation, fieldName);
        return propertyBuilder;
    }

    private static void ValidateName(string name, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A DuckDB STRUCT column name cannot be empty.", parameterName);
        }
    }

    private static void ConfigureStructField(IMutableProperty property, string structColumnName, string[] nestedFieldNames)
    {
        ValidateName(structColumnName, nameof(structColumnName));
        ArgumentNullException.ThrowIfNull(nestedFieldNames);
        foreach (var nestedName in nestedFieldNames)
        {
            ValidateName(nestedName, nameof(nestedFieldNames));
        }

        var leafFieldName = property.FindAnnotation(StructFieldNameAnnotation)?.Value as string ?? ToCamelCase(property.Name);
        property.SetAnnotation("AdoNet:DuckDB:StructField", new DuckDbStructFieldInfo(
            structColumnName,
            nestedFieldNames.ToArray(),
            leafFieldName,
            property.GetColumnName() ?? property.Name,
            property.GetColumnType(),
            property.IsNullable,
            typeof(object),
            IsRootNullable: false));
    }

    private static void UpdateLeafFieldName(IMutableProperty property, string fieldName)
    {
        if (property.FindAnnotation("AdoNet:DuckDB:StructField")?.Value is DuckDbStructFieldInfo info)
        {
            property.SetAnnotation("AdoNet:DuckDB:StructField", info with { LeafFieldName = fieldName });
        }
    }

    private static string ToCamelCase(string name)
        => name.Length == 0 || !char.IsUpper(name[0])
            ? name
            : char.ToLowerInvariant(name[0]) + name[1..];
}

/// <summary>Declares that a complex property is stored as a native DuckDB STRUCT column.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class UseStructMappingAttribute : Attribute
{
}

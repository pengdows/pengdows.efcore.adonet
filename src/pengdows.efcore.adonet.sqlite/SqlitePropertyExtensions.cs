using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore;

/// <summary>Microsoft's SQLite property extensions: the value-generation strategy, stored as one annotation.</summary>
public static class SqlitePropertyExtensions
{
    /// <summary>The annotation holding the SQLite value-generation strategy.</summary>
    public const string ValueGenerationStrategyAnnotation = "Sqlite:ValueGenerationStrategy";

    public static SqliteValueGenerationStrategy GetValueGenerationStrategy(this IReadOnlyProperty property)
        => (SqliteValueGenerationStrategy?)property.FindAnnotation(ValueGenerationStrategyAnnotation)?.Value
            ?? (property.GetDefaultValueSql() is not null || property.GetComputedColumnSql() is not null || property.TryGetDefaultValue(out _)
                ? SqliteValueGenerationStrategy.None
                : property.GetDefaultValueGenerationStrategy());

    public static SqliteValueGenerationStrategy GetDefaultValueGenerationStrategy(this IReadOnlyProperty property)
    {
        if (property.TryGetDefaultValue(out _)
            || property.GetDefaultValueSql() is not null
            || property.GetComputedColumnSql() is not null
            || property.IsForeignKey()
            || property.ValueGenerated == ValueGenerated.Never
            || string.Equals(property.DeclaringType.GetMappingStrategy(), "TPC", StringComparison.Ordinal))
        {
            return SqliteValueGenerationStrategy.None;
        }

        var primaryKey = property.DeclaringType.ContainingEntityType.FindPrimaryKey();
        if (primaryKey is not { Properties.Count: 1 } || primaryKey.Properties[0] != property)
        {
            return SqliteValueGenerationStrategy.None;
        }

        var clrType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
        // Value-generation conventions run while the model is still being built. Resolving the full type mapping here
        // requires a finalized model and throws when another entity's key changes during OnModelCreating. The configured
        // converter/provider CLR type annotations are available at convention time and are enough to identify integer keys.
        var providerType = property.GetValueConverter()?.ProviderClrType ?? property.GetProviderClrType() ?? clrType;
        return IsInteger(clrType) && IsInteger(providerType)
            ? SqliteValueGenerationStrategy.Autoincrement
            : SqliteValueGenerationStrategy.None;
    }

    private static bool IsInteger(Type type)
        => Type.GetTypeCode(type) is TypeCode.Byte or TypeCode.SByte or TypeCode.Int16 or TypeCode.UInt16
            or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64;

    public static SqliteValueGenerationStrategy? GetValueGenerationStrategy(this IReadOnlyRelationalPropertyOverrides overrides)
        => (SqliteValueGenerationStrategy?)overrides.FindAnnotation(ValueGenerationStrategyAnnotation)?.Value;

    public static SqliteValueGenerationStrategy GetValueGenerationStrategy(
        this IReadOnlyProperty property,
        in StoreObjectIdentifier storeObject)
        => property.FindOverrides(storeObject)?.GetValueGenerationStrategy() ?? property.GetValueGenerationStrategy();

    public static void SetValueGenerationStrategy(
        this IMutableProperty property,
        SqliteValueGenerationStrategy? value,
        in StoreObjectIdentifier storeObject)
        => property.GetOrCreateOverrides(storeObject).SetAnnotation(ValueGenerationStrategyAnnotation, value);

    public static SqliteValueGenerationStrategy? SetValueGenerationStrategy(
        this IConventionProperty property,
        SqliteValueGenerationStrategy? value,
        in StoreObjectIdentifier storeObject,
        bool fromDataAnnotation = false)
        => property.GetOrCreateOverrides(storeObject, fromDataAnnotation).SetValueGenerationStrategy(value, fromDataAnnotation);

    public static void SetValueGenerationStrategy(this IMutableProperty property, SqliteValueGenerationStrategy? value)
        => property.SetOrRemoveAnnotation(ValueGenerationStrategyAnnotation, value);

    public static SqliteValueGenerationStrategy? SetValueGenerationStrategy(this IConventionProperty property, SqliteValueGenerationStrategy? value, bool fromDataAnnotation = false)
        => (SqliteValueGenerationStrategy?)property.SetOrRemoveAnnotation(ValueGenerationStrategyAnnotation, value, fromDataAnnotation)?.Value;

    public static void SetValueGenerationStrategy(this IMutableRelationalPropertyOverrides overrides, SqliteValueGenerationStrategy? value)
        => overrides.SetOrRemoveAnnotation(ValueGenerationStrategyAnnotation, value);

    public static SqliteValueGenerationStrategy? SetValueGenerationStrategy(this IConventionRelationalPropertyOverrides overrides, SqliteValueGenerationStrategy? value, bool fromDataAnnotation = false)
        => (SqliteValueGenerationStrategy?)overrides.SetOrRemoveAnnotation(ValueGenerationStrategyAnnotation, value, fromDataAnnotation)?.Value;

    public static ConfigurationSource? GetValueGenerationStrategyConfigurationSource(this IConventionProperty property)
        => property.FindAnnotation(ValueGenerationStrategyAnnotation)?.GetConfigurationSource();

    public static ConfigurationSource? GetValueGenerationStrategyConfigurationSource(this IConventionProperty property, in StoreObjectIdentifier storeObject)
        => property.FindOverrides(storeObject)?.GetValueGenerationStrategyConfigurationSource();

    public static ConfigurationSource? GetValueGenerationStrategyConfigurationSource(this IConventionRelationalPropertyOverrides overrides)
        => overrides.FindAnnotation(ValueGenerationStrategyAnnotation)?.GetConfigurationSource();

    public static int? GetSrid(this IReadOnlyProperty property, in StoreObjectIdentifier storeObject)
        => property.FindAnnotation(pengdows.efcore.adonet.sqlite.SqliteModelOptionsExtensions.SridAnnotation)?.Value as int?
            ?? property.FindSharedStoreObjectRootProperty(storeObject)?.GetSrid(storeObject);

    public static void SetSrid(this IMutableProperty property, int? srid)
        => property.SetOrRemoveAnnotation(pengdows.efcore.adonet.sqlite.SqliteModelOptionsExtensions.SridAnnotation, srid);

    public static int? SetSrid(this IConventionProperty property, int? srid, bool fromDataAnnotation = false)
        => (int?)property.SetOrRemoveAnnotation(pengdows.efcore.adonet.sqlite.SqliteModelOptionsExtensions.SridAnnotation, srid, fromDataAnnotation)?.Value;

    public static ConfigurationSource? GetSridConfigurationSource(this IConventionProperty property)
        => property.FindAnnotation(pengdows.efcore.adonet.sqlite.SqliteModelOptionsExtensions.SridAnnotation)?.GetConfigurationSource();

    public static int? GetSrid(this IReadOnlyProperty property)
        => property.FindAnnotation(pengdows.efcore.adonet.sqlite.SqliteModelOptionsExtensions.SridAnnotation)?.Value as int?
            ?? property.FindAnnotation(pengdows.efcore.adonet.sqlite.SqliteModelOptionsExtensions.LegacySridAnnotation)?.Value as int?;
}

/// <summary>Microsoft's <c>UseAutoincrement</c> on property builders.</summary>
public static class SqlitePropertyBuilderExtensions
{
    public static PropertyBuilder HasSrid(this PropertyBuilder builder, int srid)
    {
        builder.Metadata.SetSrid(srid);
        return builder;
    }

    public static PropertyBuilder<TProperty> HasSrid<TProperty>(this PropertyBuilder<TProperty> builder, int srid)
        => (PropertyBuilder<TProperty>)HasSrid((PropertyBuilder)builder, srid);

    public static PropertyBuilder UseAutoincrement(this PropertyBuilder propertyBuilder)
    {
        propertyBuilder.Metadata.SetValueGenerationStrategy(SqliteValueGenerationStrategy.Autoincrement);
        return propertyBuilder;
    }

    public static PropertyBuilder<TProperty> UseAutoincrement<TProperty>(this PropertyBuilder<TProperty> propertyBuilder)
        => (PropertyBuilder<TProperty>)((PropertyBuilder)propertyBuilder).UseAutoincrement();

    public static ColumnBuilder UseAutoincrement(this ColumnBuilder columnBuilder)
    {
        columnBuilder.Overrides.SetAnnotation(SqlitePropertyExtensions.ValueGenerationStrategyAnnotation, SqliteValueGenerationStrategy.Autoincrement);
        return columnBuilder;
    }

    public static IConventionPropertyBuilder? HasValueGenerationStrategy(this IConventionPropertyBuilder propertyBuilder, SqliteValueGenerationStrategy? strategy, bool fromDataAnnotation = false)
    {
        if (!propertyBuilder.CanSetValueGenerationStrategy(strategy, fromDataAnnotation))
        {
            return null;
        }

        propertyBuilder.Metadata.SetValueGenerationStrategy(strategy, fromDataAnnotation);
        return propertyBuilder;
    }

    public static bool CanSetValueGenerationStrategy(this IConventionPropertyBuilder propertyBuilder, SqliteValueGenerationStrategy? strategy, bool fromDataAnnotation = false)
        => propertyBuilder.CanSetAnnotation(SqlitePropertyExtensions.ValueGenerationStrategyAnnotation, strategy, fromDataAnnotation);

    public static IConventionPropertyBuilder? HasSrid(this IConventionPropertyBuilder propertyBuilder, int? srid, bool fromDataAnnotation = false)
    {
        if (!propertyBuilder.CanSetSrid(srid, fromDataAnnotation))
        {
            return null;
        }

        propertyBuilder.Metadata.SetSrid(srid, fromDataAnnotation);
        return propertyBuilder;
    }

    public static bool CanSetSrid(this IConventionPropertyBuilder propertyBuilder, int? srid, bool fromDataAnnotation = false)
        => propertyBuilder.CanSetAnnotation(pengdows.efcore.adonet.sqlite.SqliteModelOptionsExtensions.SridAnnotation, srid, fromDataAnnotation);
}

/// <summary>SQLite options for properties declared inside a complex type.</summary>
public static class SqliteComplexTypePropertyBuilderExtensions
{
    public static ComplexTypePropertyBuilder HasSrid(this ComplexTypePropertyBuilder builder, int srid)
    {
        builder.Metadata.SetAnnotation(pengdows.efcore.adonet.sqlite.SqliteModelOptionsExtensions.SridAnnotation, srid);
        return builder;
    }

    public static ComplexTypePropertyBuilder<TProperty> HasSrid<TProperty>(this ComplexTypePropertyBuilder<TProperty> builder, int srid)
        => (ComplexTypePropertyBuilder<TProperty>)HasSrid((ComplexTypePropertyBuilder)builder, srid);

    public static ComplexTypePropertyBuilder UseAutoincrement(this ComplexTypePropertyBuilder builder)
    {
        builder.Metadata.SetAnnotation(SqlitePropertyExtensions.ValueGenerationStrategyAnnotation, SqliteValueGenerationStrategy.Autoincrement);
        return builder;
    }

    public static ComplexTypePropertyBuilder<TProperty> UseAutoincrement<TProperty>(this ComplexTypePropertyBuilder<TProperty> builder)
        => (ComplexTypePropertyBuilder<TProperty>)UseAutoincrement((ComplexTypePropertyBuilder)builder);
}

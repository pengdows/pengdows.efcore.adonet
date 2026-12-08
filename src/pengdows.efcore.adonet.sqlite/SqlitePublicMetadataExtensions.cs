using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using pengdows.efcore.adonet;
using pengdows.efcore.adonet.sqlite;

namespace Microsoft.EntityFrameworkCore;

/// <summary>Convention and metadata APIs for the SQLite RETURNING setting.</summary>
public static class SqliteEntityTypeExtensions
{
    public static bool IsSqlReturningClauseUsed(this IReadOnlyEntityType entityType)
        => ReturningClauseSetting(entityType, SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation)
            ?? ReturningClauseSetting(entityType, AdoNetAnnotationNames.UseReturningClause)
            ?? true;

    public static bool IsSqlReturningClauseUsed(this IReadOnlyEntityType entityType, in StoreObjectIdentifier storeObject)
        => entityType.FindMappingFragment(storeObject)?.FindAnnotation(SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation)?.Value is bool value
            ? value
            : entityType.IsSqlReturningClauseUsed();

    private static bool? ReturningClauseSetting(IReadOnlyEntityType entityType, string annotation)
    {
        if (entityType.FindAnnotation(annotation)?.Value is bool value)
        {
            return value;
        }

        if (entityType.FindAnnotation(AdoNetAnnotationNames.UseReturningClause)?.Value is bool legacyValue)
        {
            return legacyValue;
        }

        if (entityType.BaseType is not null
            && string.Equals(entityType.GetMappingStrategy(), "TPH", StringComparison.Ordinal))
        {
            return ReturningClauseSetting(entityType.GetRootType(), annotation);
        }

        return entityType.GetRootType() == entityType
            ? null
            : ReturningClauseSetting(entityType.GetRootType(), annotation);
    }

    public static void UseSqlReturningClause(this IMutableEntityType entityType, bool? value)
        => entityType.SetOrRemoveAnnotation(SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation, value);

    public static bool? UseSqlReturningClause(this IConventionEntityType entityType, bool? value, bool fromDataAnnotation = false)
        => (bool?)entityType.SetOrRemoveAnnotation(SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation, value, fromDataAnnotation)?.Value;

    public static ConfigurationSource? GetUseSqlReturningClauseConfigurationSource(this IConventionEntityType entityType)
        => entityType.FindAnnotation(SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation)?.GetConfigurationSource();

    public static ConfigurationSource? GetUseSqlReturningClauseConfigurationSource(this IConventionEntityType entityType, in StoreObjectIdentifier storeObject)
        => entityType.FindMappingFragment(storeObject)?.FindAnnotation(SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation)?.GetConfigurationSource()
            ?? entityType.GetUseSqlReturningClauseConfigurationSource();

    public static void UseSqlReturningClause(this IMutableEntityType entityType, bool? value, in StoreObjectIdentifier storeObject)
    {
        if (StoreObjectIdentifier.Create(entityType, storeObject.StoreObjectType) == storeObject)
        {
            entityType.UseSqlReturningClause(value);
        }
        else
        {
            entityType.GetOrCreateMappingFragment(storeObject).SetOrRemoveAnnotation(SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation, value);
        }
    }

    public static bool? UseSqlReturningClause(this IConventionEntityType entityType, bool? value, in StoreObjectIdentifier storeObject, bool fromDataAnnotation = false)
    {
        if (StoreObjectIdentifier.Create(entityType, storeObject.StoreObjectType) == storeObject)
        {
            return entityType.UseSqlReturningClause(value, fromDataAnnotation);
        }

        return (bool?)entityType.GetOrCreateMappingFragment(storeObject, fromDataAnnotation)
            .SetOrRemoveAnnotation(SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation, value, fromDataAnnotation)?.Value;
    }
}

/// <summary>Convention-builder APIs for the SQLite RETURNING setting.</summary>
public static class SqliteEntityTypeBuilderExtensions
{
    public static IConventionEntityTypeBuilder? UseSqlReturningClause(this IConventionEntityTypeBuilder builder, bool? value, bool fromDataAnnotation = false)
    {
        if (!builder.CanUseSqlReturningClause(value, fromDataAnnotation))
        {
            return null;
        }
        builder.Metadata.UseSqlReturningClause(value, fromDataAnnotation);
        return builder;
    }

    public static IConventionEntityTypeBuilder? UseSqlReturningClause(this IConventionEntityTypeBuilder builder, bool? value, in StoreObjectIdentifier storeObject, bool fromDataAnnotation = false)
    {
        if (!builder.CanUseSqlReturningClause(value, storeObject, fromDataAnnotation))
        {
            return null;
        }
        builder.Metadata.UseSqlReturningClause(value, storeObject, fromDataAnnotation);
        return builder;
    }

    public static bool CanUseSqlReturningClause(this IConventionEntityTypeBuilder builder, bool? value, bool fromDataAnnotation = false)
        => builder.CanSetAnnotation(SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation, value, fromDataAnnotation);

    public static bool CanUseSqlReturningClause(this IConventionEntityTypeBuilder builder, bool? value, in StoreObjectIdentifier storeObject, bool fromDataAnnotation = false)
        => StoreObjectIdentifier.Create(builder.Metadata, storeObject.StoreObjectType) == storeObject
            ? builder.CanSetAnnotation(SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation, value, fromDataAnnotation)
            : builder.Metadata.GetOrCreateMappingFragment(storeObject, fromDataAnnotation).Builder
                .CanSetAnnotation(SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation, value, fromDataAnnotation);
}

/// <summary>SQLite relational table helpers.</summary>
public static class SqliteTableExtensions
{
    public static bool IsSqlReturningClauseUsed(this ITable table)
        => table.EntityTypeMappings.All(mapping => mapping.TypeBase is not IReadOnlyEntityType entityType || entityType.IsSqlReturningClauseUsed());
}

/// <summary>SQLite RETURNING metadata helpers for entity type mapping fragments.</summary>
public static class SqliteEntityTypeMappingFragmentExtensions
{
    public static ConfigurationSource? GetUseSqlReturningClauseConfigurationSource(this IConventionEntityTypeMappingFragment fragment)
        => fragment.FindAnnotation(SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation)?.GetConfigurationSource();

    public static bool IsSqlReturningClauseUsed(this IReadOnlyEntityTypeMappingFragment fragment)
        => fragment.FindAnnotation(SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation)?.Value as bool?
            ?? fragment.EntityType.IsSqlReturningClauseUsed(fragment.StoreObject);

    public static void UseSqlReturningClause(this IMutableEntityTypeMappingFragment fragment, bool? value)
        => fragment.SetOrRemoveAnnotation(SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation, value);

    public static bool? UseSqlReturningClause(this IConventionEntityTypeMappingFragment fragment, bool? value, bool fromDataAnnotation = false)
        => (bool?)fragment.SetOrRemoveAnnotation(SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation, value, fromDataAnnotation)?.Value;
}

/// <summary>SQLite table-builder extensions for the SQL RETURNING setting.</summary>
public static class SqliteTableBuilderExtensions
{
    public static TableBuilder UseSqlReturningClause(this TableBuilder builder, bool useSqlReturningClause = true)
    {
        builder.Metadata.SetAnnotation(pengdows.efcore.adonet.sqlite.SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation, useSqlReturningClause);
        return builder;
    }

    public static TableBuilder<TEntity> UseSqlReturningClause<TEntity>(this TableBuilder<TEntity> builder, bool useSqlReturningClause = true)
        where TEntity : class
        => (TableBuilder<TEntity>)UseSqlReturningClause((TableBuilder)builder, useSqlReturningClause);

    public static SplitTableBuilder UseSqlReturningClause(this SplitTableBuilder builder, bool useSqlReturningClause = true)
    {
        builder.MappingFragment.SetAnnotation(pengdows.efcore.adonet.sqlite.SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation, useSqlReturningClause);
        return builder;
    }

    public static SplitTableBuilder<TEntity> UseSqlReturningClause<TEntity>(this SplitTableBuilder<TEntity> builder, bool useSqlReturningClause = true)
        where TEntity : class
        => (SplitTableBuilder<TEntity>)UseSqlReturningClause((SplitTableBuilder)builder, useSqlReturningClause);

    public static OwnedNavigationTableBuilder UseSqlReturningClause(this OwnedNavigationTableBuilder builder, bool useSqlReturningClause = true)
    {
        builder.Metadata.SetAnnotation(pengdows.efcore.adonet.sqlite.SqliteModelOptionsExtensions.UseSqlReturningClauseAnnotation, useSqlReturningClause);
        return builder;
    }

    public static OwnedNavigationTableBuilder<TOwner, TDependent> UseSqlReturningClause<TOwner, TDependent>(this OwnedNavigationTableBuilder<TOwner, TDependent> builder, bool useSqlReturningClause = true)
        where TOwner : class where TDependent : class
        => (OwnedNavigationTableBuilder<TOwner, TDependent>)UseSqlReturningClause((OwnedNavigationTableBuilder)builder, useSqlReturningClause);
}

/// <summary>SQLite property-builder SRID helpers.</summary>

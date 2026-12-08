using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.Logging;
using pengdows.efcore.adonet.Infrastructure;

namespace pengdows.efcore.adonet.sqlite;

/// <summary>Validates SQLite's schema, shared-table, spatial, and store-generation model constraints.</summary>
internal sealed class SqliteModelValidator(
    ModelValidatorDependencies dependencies,
    RelationalModelValidatorDependencies relationalDependencies,
    IAdoNetDialect dialect)
    : AdoNetModelValidator(dependencies, relationalDependencies, dialect)
{
    public override void Validate(IModel model, IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        base.Validate(model, logger);
        if (model.GetEntityTypes().Any(entityType => entityType.GetSchema() is not null))
        {
            logger.Logger.LogWarning(SqliteEventId.SchemaConfiguredWarning, "SQLite ignores configured schemas.");
        }

        foreach (var entityType in model.GetEntityTypes().Where(entityType => entityType.GetSchema() is not null))
        {
            logger.Logger.LogWarning(
                SqliteEventId.SchemaConfiguredWarning,
                "SQLite ignores schema '{Schema}' configured for entity type '{EntityType}'.",
                entityType.GetSchema(),
                entityType.DisplayName());
        }

        foreach (var sequence in model.GetSequences())
        {
            logger.Logger.LogWarning(
                SqliteEventId.SequenceConfiguredWarning,
                "SQLite does not support sequences. Sequence '{Sequence}' will be ignored.",
                sequence.Name);
        }

        foreach (var group in model.GetEntityTypes()
            .Where(entityType => entityType.GetTableName() is not null)
            .GroupBy(entityType => StoreObjectIdentifier.Table(entityType.GetTableName()!, entityType.GetSchema())))
        {
            var mappedTypes = group.ToArray();
            ValidateSharedColumnSrids(mappedTypes, group.Key);
            ValidateSharedReturningSettings(mappedTypes, group.Key);
        }
    }

    protected override void ValidateCompatible(
        IProperty property,
        IProperty duplicateProperty,
        string columnName,
        in StoreObjectIdentifier storeObject,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        base.ValidateCompatible(property, duplicateProperty, columnName, storeObject, logger);

        if (property.GetSrid(storeObject) != duplicateProperty.GetSrid(storeObject))
        {
            throw new InvalidOperationException(
                $"Properties '{duplicateProperty.DeclaringType.DisplayName()}.{duplicateProperty.Name}' and "
                + $"'{property.DeclaringType.DisplayName()}.{property.Name}' map to column '{columnName}' in "
                + $"'{storeObject.DisplayName()}' with different SRIDs.");
        }
    }

    protected override void ValidateSharedTableCompatibility(
        IReadOnlyList<IEntityType> mappedTypes,
        in StoreObjectIdentifier storeObject,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        ValidateSharedColumnSrids(mappedTypes, storeObject);
        ValidateSharedReturningSettings(mappedTypes, storeObject);

        base.ValidateSharedTableCompatibility(mappedTypes, storeObject, logger);
    }

    private static void ValidateSharedReturningSettings(
        IReadOnlyList<IEntityType> mappedTypes,
        in StoreObjectIdentifier storeObject)
    {
        bool? firstSetting = null;
        IEntityType? firstEntityType = null;
        foreach (var entityType in mappedTypes)
        {
            if (((IConventionEntityType)entityType).GetUseSqlReturningClauseConfigurationSource() is null)
            {
                continue;
            }

            var setting = entityType.IsSqlReturningClauseUsed(storeObject);
            if (firstSetting is null)
            {
                (firstSetting, firstEntityType) = (setting, entityType);
            }
            else if (setting != firstSetting)
            {
                throw new InvalidOperationException(
                    $"The entities '{firstEntityType!.DisplayName()}' and '{entityType.DisplayName()}' share "
                    + $"'{storeObject.DisplayName()}' but configure incompatible SQLite RETURNING settings.");
            }
        }
    }

    private static void ValidateSharedColumnSrids(IReadOnlyList<IEntityType> mappedTypes, in StoreObjectIdentifier storeObject)
    {
        var storeObjectCopy = storeObject;
        var mappedProperties = mappedTypes
            .SelectMany(entityType => entityType.GetProperties())
            .Select(property => (Property: property, Column: property.GetColumnName(storeObjectCopy)))
            .Where(mapping => mapping.Column is not null)
            .ToArray();

        for (var leftIndex = 0; leftIndex < mappedProperties.Length; leftIndex++)
        {
            var left = mappedProperties[leftIndex];
            var leftSrid = left.Property.GetSrid(storeObject);
            for (var rightIndex = leftIndex + 1; rightIndex < mappedProperties.Length; rightIndex++)
            {
                var right = mappedProperties[rightIndex];
                if (left.Property.DeclaringType == right.Property.DeclaringType
                    || !string.Equals(left.Column, right.Column, StringComparison.Ordinal)
                    || leftSrid == right.Property.GetSrid(storeObject))
                {
                    continue;
                }

                throw new InvalidOperationException(
                    $"Properties '{right.Property.DeclaringType.DisplayName()}.{right.Property.Name}' and "
                    + $"'{left.Property.DeclaringType.DisplayName()}.{left.Property.Name}' map to column '{left.Column}' in "
                    + $"'{storeObject.DisplayName()}' with different SRIDs.");
            }
        }
    }

    protected override void ValidateValueGeneration(
        IEntityType entityType,
        IKey key,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        base.ValidateValueGeneration(entityType, key, logger);

        if (entityType.FindPrimaryKey() == key
            && key.Properties.Count(IsInteger) > 1
            && key.Properties.Any(property => IsInteger(property)
                && property.ValueGenerated == ValueGenerated.OnAdd
                && !property.TryGetDefaultValue(out _)
                && property.GetDefaultValueSql() is null
                && !property.IsForeignKey()))
        {
            logger.Logger.LogWarning(
                SqliteEventId.CompositeKeyWithValueGeneration,
                "Composite primary key on '{EntityType}' contains an integer property configured for value generation; SQLite cannot autoincrement composite keys.",
                entityType.DisplayName());
        }
    }

    private static bool IsInteger(IProperty property)
        => IsInteger(Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType);

    private static bool IsInteger(Type type)
        => Type.GetTypeCode(type) is TypeCode.Byte or TypeCode.SByte or TypeCode.Int16 or TypeCode.UInt16
            or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64;
}

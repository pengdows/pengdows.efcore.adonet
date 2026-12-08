using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Text.RegularExpressions;

namespace pengdows.efcore.adonet.mysql;

/// <summary>
///     MySQL's model options read and set on the metadata itself, under the names Oracle's MySql.EntityFrameworkCore (and Pomelo)
///     gives them: what <see cref="MySqlModelOptionsExtensions" /> and <see cref="MySqlFullTextExtensions" /> set, for conventions
///     and code that work on the model. The names and signatures come from that package's public API, not its code.
/// </summary>
public static class MySqlMetadataExtensions
{
    /// <summary>The entity type's own character set.</summary>
    public static string? GetCharSet(this IReadOnlyEntityType entityType)
        => entityType[MySqlModelOptionsExtensions.CharSetAnnotation] as string;

    /// <summary>Sets the entity type's character set; null removes it.</summary>
    public static void SetCharSet(this IMutableEntityType entityType, string? charSet)
        => entityType.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CharSetAnnotation, Checked(charSet));

    /// <summary>Sets the entity type's character set from a convention or data annotation; null removes it.</summary>
    public static string? SetCharSet(this IConventionEntityType entityType, string? charSet, bool fromDataAnnotation = false)
        => (string?)entityType.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CharSetAnnotation, Checked(charSet), fromDataAnnotation)?.Value;

    /// <summary>Where the entity type's character set came from.</summary>
    public static ConfigurationSource? GetCharSetConfigurationSource(this IConventionEntityType entityType)
        => entityType.FindAnnotation(MySqlModelOptionsExtensions.CharSetAnnotation)?.GetConfigurationSource();

    /// <summary>Where the model's character set was configured.</summary>
    public static ConfigurationSource? GetCharSetConfigurationSource(this IConventionModel model)
        => model.FindAnnotation(MySqlModelOptionsExtensions.CharSetAnnotation)?.GetConfigurationSource();

    /// <summary>The entity type's charset delegation modes.</summary>
    public static DelegationModes? GetCharSetDelegation(this IReadOnlyEntityType entityType)
        => entityType[MySqlModelOptionsExtensions.CharSetDelegationAnnotation] as DelegationModes?;

    /// <summary>Sets the entity type's character set delegation modes.</summary>
    public static void SetCharSetDelegation(this IMutableEntityType entityType, DelegationModes? delegationModes)
        => entityType.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CharSetDelegationAnnotation, delegationModes);

    /// <summary>Sets the entity type's character set delegation modes from a convention or data annotation.</summary>
    public static DelegationModes? SetCharSetDelegation(this IConventionEntityType entityType, DelegationModes? delegationModes, bool fromDataAnnotation = false)
        => (DelegationModes?)entityType.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CharSetDelegationAnnotation, delegationModes, fromDataAnnotation)?.Value;

    /// <summary>Where the entity type's character set delegation modes were configured.</summary>
    public static ConfigurationSource? GetCharSetDelegationConfigurationSource(this IConventionEntityType entityType)
        => entityType.FindAnnotation(MySqlModelOptionsExtensions.CharSetDelegationAnnotation)?.GetConfigurationSource();

    /// <summary>The effective character set delegation modes for the entity type.</summary>
    public static DelegationModes GetActualCharSetDelegation(this IReadOnlyEntityType entityType)
        => ActualDelegation(entityType.GetCharSetDelegation());

    /// <summary>The entity type's own collation.</summary>
    public static string? GetCollation(this IReadOnlyEntityType entityType)
        => entityType[MySqlModelOptionsExtensions.CollationAnnotation] as string;

    /// <summary>Sets the entity type's collation; null removes it.</summary>
    public static void SetCollation(this IMutableEntityType entityType, string? collation)
        => entityType.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CollationAnnotation, Checked(collation));

    /// <summary>Sets the entity type's collation from a convention or data annotation; null removes it.</summary>
    public static string? SetCollation(this IConventionEntityType entityType, string? collation, bool fromDataAnnotation = false)
        => (string?)entityType.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CollationAnnotation, Checked(collation), fromDataAnnotation)?.Value;

    /// <summary>Where the entity type's collation came from.</summary>
    public static ConfigurationSource? GetCollationConfigurationSource(this IConventionEntityType entityType)
        => entityType.FindAnnotation(MySqlModelOptionsExtensions.CollationAnnotation)?.GetConfigurationSource();

    /// <summary>The entity type's collation delegation modes.</summary>
    public static DelegationModes? GetCollationDelegation(this IReadOnlyEntityType entityType)
        => entityType[MySqlModelOptionsExtensions.CollationDelegationAnnotation] as DelegationModes?;

    /// <summary>Sets the entity type's collation delegation modes.</summary>
    public static void SetCollationDelegation(this IMutableEntityType entityType, DelegationModes? delegationModes)
        => entityType.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CollationDelegationAnnotation, delegationModes);

    /// <summary>Sets the entity type's collation delegation modes from a convention or data annotation.</summary>
    public static DelegationModes? SetCollationDelegation(this IConventionEntityType entityType, DelegationModes? delegationModes, bool fromDataAnnotation = false)
        => (DelegationModes?)entityType.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CollationDelegationAnnotation, delegationModes, fromDataAnnotation)?.Value;

    /// <summary>Where the entity type's collation delegation modes were configured.</summary>
    public static ConfigurationSource? GetCollationDelegationConfigurationSource(this IConventionEntityType entityType)
        => entityType.FindAnnotation(MySqlModelOptionsExtensions.CollationDelegationAnnotation)?.GetConfigurationSource();

    /// <summary>The effective collation delegation modes for the entity type.</summary>
    public static DelegationModes GetActualCollationDelegation(this IReadOnlyEntityType entityType)
        => ActualDelegation(entityType.GetCollationDelegation());

    /// <summary>The table's options (ENGINE, ROW_FORMAT ...), by name.</summary>
    public static Dictionary<string, string> GetTableOptions(this IReadOnlyEntityType entityType)
        => MySqlTableOptions.Deserialize(entityType[MySqlModelOptionsExtensions.StoreOptionsAnnotation] as string);

    /// <summary>Sets the table's options, each validated as <c>HasTableOption</c> validates it; null or empty removes them.</summary>
    /// <exception cref="ArgumentException">A name isn't an option name, or a value could end the statement.</exception>
    public static void SetTableOptions(this IMutableEntityType entityType, Dictionary<string, string>? options)
        => entityType.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.StoreOptionsAnnotation, Serialized(options));

    /// <summary>Sets the table's options from a convention or data annotation.</summary>
    /// <exception cref="ArgumentException">A name isn't an option name, or a value could end the statement.</exception>
    public static Dictionary<string, string>? SetTableOptions(this IConventionEntityType entityType, Dictionary<string, string>? options, bool fromDataAnnotation = false)
    {
        entityType.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.StoreOptionsAnnotation, Serialized(options), fromDataAnnotation);
        return options;
    }

    /// <summary>Where the table's options came from.</summary>
    public static ConfigurationSource? GetTableOptionsConfigurationSource(this IConventionEntityType entityType)
        => entityType.FindAnnotation(MySqlModelOptionsExtensions.StoreOptionsAnnotation)?.GetConfigurationSource();

    /// <summary>The character set of the entity type or complex type.</summary>
    public static string? GetCharSet(this IReadOnlyTypeBase typeBase)
        => typeBase[MySqlModelOptionsExtensions.CharSetAnnotation] as string;

    /// <summary>The model's default character set.</summary>
    public static string? GetCharSet(this IReadOnlyModel model)
        => model[MySqlModelOptionsExtensions.CharSetAnnotation] as string;

    /// <summary>Sets the model's default character set.</summary>
    public static void SetCharSet(this IMutableModel model, string? charSet)
        => model.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CharSetAnnotation, Checked(charSet));

    /// <summary>Sets the model's default character set from a convention or data annotation.</summary>
    public static string? SetCharSet(this IConventionModel model, string? charSet, bool fromDataAnnotation = false)
        => (string?)model.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CharSetAnnotation, Checked(charSet), fromDataAnnotation)?.Value;

    /// <summary>The collation of the entity type or complex type.</summary>
    public static string? GetCollation(this IReadOnlyTypeBase typeBase)
        => typeBase[MySqlModelOptionsExtensions.CollationAnnotation] as string;

    /// <summary>The model's default value-generation strategy.</summary>
    public static MySQLValueGenerationStrategy? GetValueGenerationStrategy(this IReadOnlyModel model)
        => ParseStrategy(model[MySqlModelOptionsExtensions.ValueGenerationStrategyAnnotation]);

    /// <summary>Sets the model's default value-generation strategy.</summary>
    public static void SetValueGenerationStrategy(this IMutableModel model, MySQLValueGenerationStrategy? value)
        => model.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.ValueGenerationStrategyAnnotation, StrategyName(value));

    /// <summary>Sets the model's default value-generation strategy from a convention or data annotation.</summary>
    public static MySQLValueGenerationStrategy? SetValueGenerationStrategy(this IConventionModel model, MySQLValueGenerationStrategy? value, bool fromDataAnnotation = false)
    {
        model.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.ValueGenerationStrategyAnnotation, StrategyName(value), fromDataAnnotation);
        return value;
    }

    /// <summary>Where the model's default value-generation strategy was configured.</summary>
    public static ConfigurationSource? GetValueGenerationStrategyConfigurationSource(this IConventionModel model)
        => model.FindAnnotation(MySqlModelOptionsExtensions.ValueGenerationStrategyAnnotation)?.GetConfigurationSource();

    /// <summary>The model's charset delegation modes.</summary>
    public static DelegationModes? GetCharSetDelegation(this IReadOnlyModel model)
        => model[MySqlModelOptionsExtensions.CharSetDelegationAnnotation] as DelegationModes?;

    /// <summary>Sets the model's character set delegation modes.</summary>
    public static void SetCharSetDelegation(this IMutableModel model, DelegationModes? delegationModes)
        => model.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CharSetDelegationAnnotation, delegationModes);

    /// <summary>Sets the model's character set delegation modes from a convention or data annotation.</summary>
    public static DelegationModes? SetCharSetDelegation(this IConventionModel model, DelegationModes? delegationModes, bool fromDataAnnotation = false)
        => (DelegationModes?)model.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CharSetDelegationAnnotation, delegationModes, fromDataAnnotation)?.Value;

    /// <summary>Where the model's character set delegation modes were configured.</summary>
    public static ConfigurationSource? GetCharSetDelegationConfigurationSource(this IConventionModel model)
        => model.FindAnnotation(MySqlModelOptionsExtensions.CharSetDelegationAnnotation)?.GetConfigurationSource();

    /// <summary>The effective character set delegation modes for the model.</summary>
    public static DelegationModes GetActualCharSetDelegation(this IReadOnlyModel model)
        => ActualDelegation(model.GetCharSetDelegation());

    /// <summary>The model's collation delegation modes.</summary>
    public static DelegationModes? GetCollationDelegation(this IReadOnlyModel model)
        => model[MySqlModelOptionsExtensions.CollationDelegationAnnotation] as DelegationModes?;

    /// <summary>Sets the model's collation delegation modes.</summary>
    public static void SetCollationDelegation(this IMutableModel model, DelegationModes? delegationModes)
        => model.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CollationDelegationAnnotation, delegationModes);

    /// <summary>Sets the model's collation delegation modes from a convention or data annotation.</summary>
    public static DelegationModes? SetCollationDelegation(this IConventionModel model, DelegationModes? delegationModes, bool fromDataAnnotation = false)
        => (DelegationModes?)model.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CollationDelegationAnnotation, delegationModes, fromDataAnnotation)?.Value;

    /// <summary>Where the model's collation delegation modes were configured.</summary>
    public static ConfigurationSource? GetCollationDelegationConfigurationSource(this IConventionModel model)
        => model.FindAnnotation(MySqlModelOptionsExtensions.CollationDelegationAnnotation)?.GetConfigurationSource();

    /// <summary>The effective collation delegation modes for the model.</summary>
    public static DelegationModes GetActualCollationDelegation(this IReadOnlyModel model)
        => ActualDelegation(model.GetCollationDelegation());

    /// <summary>The default collation for character based GUID columns.</summary>
    public static string? GetGuidCollation(this IReadOnlyModel model)
        => model[MySqlModelOptionsExtensions.GuidCollationAnnotation] as string;

    /// <summary>Sets the default collation for character based GUID columns.</summary>
    public static void SetGuidCollation(this IMutableModel model, string? collation)
        => model.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.GuidCollationAnnotation, CheckedGuidCollation(collation));

    /// <summary>Sets the default GUID collation from a convention or data annotation.</summary>
    public static string? SetGuidCollation(this IConventionModel model, string? collation, bool fromDataAnnotation = false)
        => (string?)model.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.GuidCollationAnnotation, CheckedGuidCollation(collation), fromDataAnnotation)?.Value;

    /// <summary>Where the default GUID collation was configured.</summary>
    public static ConfigurationSource? GetGuidCollationConfigurationSource(this IConventionModel model)
        => model.FindAnnotation(MySqlModelOptionsExtensions.GuidCollationAnnotation)?.GetConfigurationSource();

    /// <summary>The effective GUID collation, or null when no explicit collation should be applied.</summary>
    public static string? GetActualGuidCollation(this IReadOnlyModel model, string defaultCollation)
    {
        ArgumentNullException.ThrowIfNull(defaultCollation);
        var collation = model.GetGuidCollation();
        return collation == string.Empty ? null : collation ?? defaultCollation;
    }

    /// <summary>The spatial reference system identifier configured for the property.</summary>
    public static int? GetSpatialReferenceSystem(this IReadOnlyProperty property)
        => property[MySqlModelOptionsExtensions.SpatialReferenceSystemAnnotation] as int?;

    /// <summary>The spatial reference system identifier configured for the property's column.</summary>
    public static int? GetSpatialReferenceSystem(this IReadOnlyProperty property, in StoreObjectIdentifier storeObject)
        => property.GetSpatialReferenceSystem() ?? property.FindSharedStoreObjectRootProperty(storeObject)?.GetSpatialReferenceSystem();

    /// <summary>Sets the spatial reference system identifier for the property.</summary>
    public static void SetSpatialReferenceSystem(this IMutableProperty property, int? srid)
        => property.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.SpatialReferenceSystemAnnotation, srid);

    /// <summary>Sets the spatial reference system identifier from a convention or data annotation.</summary>
    public static int? SetSpatialReferenceSystem(this IConventionProperty property, int? srid, bool fromDataAnnotation = false)
        => (int?)property.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.SpatialReferenceSystemAnnotation, srid, fromDataAnnotation)?.Value;

    /// <summary>Where the spatial reference system identifier was configured.</summary>
    public static ConfigurationSource? GetSpatialReferenceSystemConfigurationSource(this IConventionProperty property)
        => property.FindAnnotation(MySqlModelOptionsExtensions.SpatialReferenceSystemAnnotation)?.GetConfigurationSource();

    /// <summary>Whether the index is FULLTEXT; null where not said.</summary>
    public static bool? IsFullText(this IReadOnlyIndex index)
        => index[MySqlFullTextExtensions.FullTextAnnotation] as bool?;

    /// <summary>Makes the index FULLTEXT, or not; null removes the setting.</summary>
    public static void SetIsFullText(this IMutableIndex index, bool? value)
        => index.SetOrRemoveAnnotation(MySqlFullTextExtensions.FullTextAnnotation, value);

    /// <summary>Makes the index FULLTEXT, or not, from a convention or data annotation.</summary>
    public static void SetIsFullText(this IConventionIndex index, bool? value, bool fromDataAnnotation = false)
        => index.SetOrRemoveAnnotation(MySqlFullTextExtensions.FullTextAnnotation, value, fromDataAnnotation);

    /// <summary>Where the index's FULLTEXT setting came from.</summary>
    public static ConfigurationSource? GetIsFullTextConfigurationSource(this IConventionIndex index)
        => index.FindAnnotation(MySqlFullTextExtensions.FullTextAnnotation)?.GetConfigurationSource();

    /// <summary>The FULLTEXT index's parser.</summary>
    public static string? FullTextParser(this IReadOnlyIndex index)
        => index[MySqlFullTextExtensions.FullTextParserAnnotation] as string;

    /// <summary>Sets the FULLTEXT index's parser; null removes it.</summary>
    public static void SetFullTextParser(this IMutableIndex index, string? value)
        => index.SetOrRemoveAnnotation(MySqlFullTextExtensions.FullTextParserAnnotation, Checked(value));

    /// <summary>Sets the FULLTEXT index's parser from a convention or data annotation.</summary>
    public static string? SetFullTextParser(this IConventionIndex index, string? value, bool fromDataAnnotation = false)
        => (string?)index.SetOrRemoveAnnotation(MySqlFullTextExtensions.FullTextParserAnnotation, Checked(value), fromDataAnnotation)?.Value;

    /// <summary>Where the FULLTEXT index's parser came from.</summary>
    public static ConfigurationSource? GetFullTextParserConfigurationSource(this IConventionIndex index)
        => index.FindAnnotation(MySqlFullTextExtensions.FullTextParserAnnotation)?.GetConfigurationSource();

    /// <summary>Whether the index is SPATIAL; null where not said.</summary>
    public static bool? IsSpatial(this IReadOnlyIndex index)
        => index[MySqlModelOptionsExtensions.SpatialAnnotation] as bool?;

    /// <summary>Makes the index SPATIAL, or not; null removes the setting.</summary>
    public static void SetIsSpatial(this IMutableIndex index, bool? value)
        => index.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.SpatialAnnotation, value);

    /// <summary>Makes the index SPATIAL, or not, from a convention or data annotation.</summary>
    public static void SetIsSpatial(this IConventionIndex index, bool? value, bool fromDataAnnotation = false)
        => index.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.SpatialAnnotation, value, fromDataAnnotation);

    /// <summary>Where the index's SPATIAL setting came from.</summary>
    public static ConfigurationSource? GetIsSpatialConfigurationSource(this IConventionIndex index)
        => index.FindAnnotation(MySqlModelOptionsExtensions.SpatialAnnotation)?.GetConfigurationSource();

    /// <summary>The index's prefix lengths, one for each column (0 for a whole column).</summary>
    public static int[]? PrefixLength(this IReadOnlyIndex index)
        => index[MySqlModelOptionsExtensions.PrefixLengthAnnotation] as int[];

    /// <summary>Sets the index's prefix lengths; null removes them.</summary>
    public static void SetPrefixLength(this IMutableIndex index, int[]? values)
        => index.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.PrefixLengthAnnotation, values);

    /// <summary>Sets the index's prefix lengths from a convention or data annotation.</summary>
    public static int[]? SetPrefixLength(this IConventionIndex index, int[]? values, bool fromDataAnnotation = false)
        => (int[]?)index.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.PrefixLengthAnnotation, values, fromDataAnnotation)?.Value;

    /// <summary>Where the index's prefix lengths came from.</summary>
    public static ConfigurationSource? GetPrefixLengthConfigurationSource(this IConventionIndex index)
        => index.FindAnnotation(MySqlModelOptionsExtensions.PrefixLengthAnnotation)?.GetConfigurationSource();

    /// <summary>The key's prefix lengths, one for each column (0 for a whole column).</summary>
    public static int[]? PrefixLength(this IReadOnlyKey key)
        => key[MySqlModelOptionsExtensions.PrefixLengthAnnotation] as int[];

    /// <summary>Sets the key's prefix lengths; null removes them.</summary>
    public static void SetPrefixLength(this IMutableKey key, int[]? values)
        => key.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.PrefixLengthAnnotation, values);

    /// <summary>Sets the key's prefix lengths from a convention or data annotation.</summary>
    public static void SetPrefixLength(this IConventionKey key, int[]? values, bool fromDataAnnotation = false)
        => key.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.PrefixLengthAnnotation, values, fromDataAnnotation);

    /// <summary>Where the key's prefix lengths came from.</summary>
    public static ConfigurationSource? GetPrefixLengthConfigurationSource(this IConventionKey key)
        => key.FindAnnotation(MySqlModelOptionsExtensions.PrefixLengthAnnotation)?.GetConfigurationSource();

    /// <summary>The column's own character set.</summary>
    public static string? GetCharSet(this IReadOnlyProperty property)
        => property[MySqlModelOptionsExtensions.CharSetAnnotation] as string ?? property.GetMySqlLegacyCharSet();

    /// <summary>The character set configured for the property's column in a particular table.</summary>
    public static string? GetCharSet(this IReadOnlyProperty property, in StoreObjectIdentifier storeObject)
        => property.FindAnnotation(MySqlModelOptionsExtensions.CharSetAnnotation) is { } annotation
            ? annotation.Value as string ?? property.GetMySqlLegacyCharSet()
            : property.FindSharedStoreObjectRootProperty(storeObject)?.GetCharSet(storeObject);

    /// <summary>Where the property's character set was configured.</summary>
    public static ConfigurationSource? GetCharSetConfigurationSource(this IConventionProperty property)
        => property.FindAnnotation(MySqlModelOptionsExtensions.CharSetAnnotation)?.GetConfigurationSource();

    /// <summary>Sets the column's character set; null removes it.</summary>
    public static string? SetCharSet(this IMutableProperty property, string? charSet)
    {
        property.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CharSetAnnotation, Checked(charSet));
        return charSet;
    }

    /// <summary>Sets the property's character set from a convention or data annotation.</summary>
    public static string? SetCharSet(this IConventionProperty property, string? charSet, bool fromDataAnnotation = false)
        => (string?)property.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CharSetAnnotation, Checked(charSet), fromDataAnnotation)?.Value;

    /// <summary>The character set written in the property's legacy column type.</summary>
    public static string? GetMySqlLegacyCharSet(this IReadOnlyProperty property)
        => LegacyColumnTypeOption(property.GetColumnType(), "CHARACTER\\s+SET");

    /// <summary>The collation retained in the property's legacy MySql annotation.</summary>
    public static string? GetMySqlLegacyCollation(this IReadOnlyProperty property)
        => property[MySqlModelOptionsExtensions.LegacyCollationAnnotation] as string;

    /// <summary>How the server generates the column's value: <c>UseMySqlIdentityColumn</c> or <c>UseMySqlComputedColumn</c>; null where it doesn't.</summary>
    public static MySQLValueGenerationStrategy GetValueGenerationStrategy(this IReadOnlyProperty property)
    {
        if (property.FindAnnotation(MySqlModelOptionsExtensions.ValueGenerationStrategyAnnotation) is { } annotation)
        {
            return ParseStrategy(annotation.Value) ?? MySQLValueGenerationStrategy.None;
        }

        if (property[AdoNetAnnotationNames.Identity] is true)
        {
            return MySQLValueGenerationStrategy.IdentityColumn;
        }

        if (property.ValueGenerated == ValueGenerated.OnAdd)
        {
            if (property.IsForeignKey()
                || property.TryGetDefaultValue(out _)
                || property.GetDefaultValueSql() is not null
                || property.GetComputedColumnSql() is not null)
            {
                return MySQLValueGenerationStrategy.None;
            }

            return property.DeclaringType.Model.GetValueGenerationStrategy() == MySQLValueGenerationStrategy.IdentityColumn
                && property.IsCompatibleIdentityColumn()
                    ? MySQLValueGenerationStrategy.IdentityColumn
                    : MySQLValueGenerationStrategy.None;
        }

        if (property.ValueGenerated == ValueGenerated.OnAddOrUpdate
            && property.IsCompatibleComputedColumn()
            && !property.IsConcurrencyToken)
        {
            return MySQLValueGenerationStrategy.ComputedColumn;
        }

        return MySQLValueGenerationStrategy.None;
    }

    /// <summary>The value-generation strategy for this property's column in a particular table.</summary>
    public static MySQLValueGenerationStrategy GetValueGenerationStrategy(this IReadOnlyProperty property, in StoreObjectIdentifier storeObject)
    {
        if (storeObject != default && property.FindOverrides(storeObject)?.FindAnnotation(MySqlModelOptionsExtensions.ValueGenerationStrategyAnnotation) is { } overrideAnnotation)
        {
            return ParseStrategy(overrideAnnotation.Value) ?? MySQLValueGenerationStrategy.None;
        }

        var strategyAnnotation = property.FindAnnotation(MySqlModelOptionsExtensions.ValueGenerationStrategyAnnotation);
        if (strategyAnnotation is not null
            && StoreObjectIdentifier.Create(property.DeclaringType, storeObject.StoreObjectType) == storeObject)
        {
            return ParseStrategy(strategyAnnotation.Value) ?? MySQLValueGenerationStrategy.None;
        }

        var sharedRoot = property.FindSharedStoreObjectRootProperty(storeObject);
        if (sharedRoot is not null)
        {
            return sharedRoot.GetValueGenerationStrategy(storeObject) == MySQLValueGenerationStrategy.IdentityColumn
                && storeObject.StoreObjectType == StoreObjectType.Table
                && !HasNonBaseForeignKeyConstraint(property, storeObject)
                    ? MySQLValueGenerationStrategy.IdentityColumn
                    : MySQLValueGenerationStrategy.None;
        }

        if (property.ValueGenerated == ValueGenerated.OnAdd)
        {
            if (storeObject.StoreObjectType != StoreObjectType.Table
                || property.TryGetDefaultValue(storeObject, out _)
                || property.GetDefaultValueSql(storeObject) is not null
                || property.GetComputedColumnSql(storeObject) is not null
                || HasNonBaseForeignKeyConstraint(property, storeObject))
            {
                return MySQLValueGenerationStrategy.None;
            }

            return property.DeclaringType.Model.GetValueGenerationStrategy() == MySQLValueGenerationStrategy.IdentityColumn
                && property.IsCompatibleIdentityColumn()
                    ? MySQLValueGenerationStrategy.IdentityColumn
                    : MySQLValueGenerationStrategy.None;
        }

        if (property.ValueGenerated == ValueGenerated.OnAddOrUpdate
            && property.IsCompatibleComputedColumn()
            && !property.IsConcurrencyToken)
        {
            return MySQLValueGenerationStrategy.ComputedColumn;
        }

        return MySQLValueGenerationStrategy.None;
    }

    /// <summary>Gets the value-generation strategy set for one table override.</summary>
    public static MySQLValueGenerationStrategy? GetValueGenerationStrategy(this IReadOnlyRelationalPropertyOverrides overrides)
        => ParseStrategy(overrides[MySqlModelOptionsExtensions.ValueGenerationStrategyAnnotation]);

    /// <summary>Sets the property's value-generation strategy for a particular table.</summary>
    public static void SetValueGenerationStrategy(this IMutableProperty property, MySQLValueGenerationStrategy? value, in StoreObjectIdentifier storeObject)
        => property.GetOrCreateOverrides(storeObject).SetValueGenerationStrategy(value);

    /// <summary>Sets the property's value-generation strategy for a particular table from a convention or data annotation.</summary>
    public static MySQLValueGenerationStrategy? SetValueGenerationStrategy(
        this IConventionProperty property,
        MySQLValueGenerationStrategy? value,
        in StoreObjectIdentifier storeObject,
        bool fromDataAnnotation = false)
        => property.GetOrCreateOverrides(storeObject, fromDataAnnotation).SetValueGenerationStrategy(value, fromDataAnnotation);

    /// <summary>Sets a table-specific value-generation strategy.</summary>
    public static void SetValueGenerationStrategy(this IMutableRelationalPropertyOverrides overrides, MySQLValueGenerationStrategy? value)
        => overrides.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.ValueGenerationStrategyAnnotation, StrategyName(value));

    /// <summary>Sets a table-specific value-generation strategy from a convention or data annotation.</summary>
    public static MySQLValueGenerationStrategy? SetValueGenerationStrategy(
        this IConventionRelationalPropertyOverrides overrides,
        MySQLValueGenerationStrategy? value,
        bool fromDataAnnotation = false)
    {
        overrides.SetOrRemoveAnnotation(
            MySqlModelOptionsExtensions.ValueGenerationStrategyAnnotation,
            StrategyName(value),
            fromDataAnnotation);
        return value;
    }

    /// <summary>Sets how the server generates the column's value, as <c>UseMySqlIdentityColumn</c> or <c>UseMySqlComputedColumn</c> do; None or null removes it.</summary>
    public static void SetValueGenerationStrategy(this IMutableProperty property, MySQLValueGenerationStrategy? value)
    {
        var (identity, strategy) = Annotations(property, value);
        property.SetOrRemoveAnnotation(AdoNetAnnotationNames.Identity, identity);
        property.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.ValueGenerationStrategyAnnotation, strategy);
        property.ValueGenerated = value switch
        {
            MySQLValueGenerationStrategy.IdentityColumn => ValueGenerated.OnAdd,
            MySQLValueGenerationStrategy.ComputedColumn => ValueGenerated.OnAddOrUpdate,
            _ => ValueGenerated.Never
        };
    }

    /// <summary>Sets how the server generates the column's value from a convention or data annotation.</summary>
    public static MySQLValueGenerationStrategy? SetValueGenerationStrategy(
        this IConventionProperty property,
        MySQLValueGenerationStrategy? value,
        bool fromDataAnnotation = false)
    {
        var (identity, strategy) = Annotations(property, value);
        property.SetOrRemoveAnnotation(AdoNetAnnotationNames.Identity, identity, fromDataAnnotation);
        property.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.ValueGenerationStrategyAnnotation, strategy, fromDataAnnotation);
        property.SetValueGenerated(
            value switch
            {
                MySQLValueGenerationStrategy.IdentityColumn => ValueGenerated.OnAdd,
                MySQLValueGenerationStrategy.ComputedColumn => ValueGenerated.OnAddOrUpdate,
                _ => null
            },
            fromDataAnnotation);
        return value;
    }

    /// <summary>Where the column's value generation strategy came from.</summary>
    public static ConfigurationSource? GetValueGenerationStrategyConfigurationSource(this IConventionProperty property)
        => (property.FindAnnotation(MySqlModelOptionsExtensions.ValueGenerationStrategyAnnotation)
                ?? property.FindAnnotation(AdoNetAnnotationNames.Identity))
            ?.GetConfigurationSource();

    /// <summary>Where the table-specific value-generation strategy was configured.</summary>
    public static ConfigurationSource? GetValueGenerationStrategyConfigurationSource(this IConventionProperty property, in StoreObjectIdentifier storeObject)
        => property.FindOverrides(storeObject)?.GetValueGenerationStrategyConfigurationSource();

    /// <summary>Where the table-specific value-generation strategy was configured.</summary>
    public static ConfigurationSource? GetValueGenerationStrategyConfigurationSource(this IConventionRelationalPropertyOverrides overrides)
        => overrides.FindAnnotation(MySqlModelOptionsExtensions.ValueGenerationStrategyAnnotation)?.GetConfigurationSource();

    /// <summary>Whether the server can generate the column's value on insert: an integer (AUTO_INCREMENT) or a date and time (CURRENT_TIMESTAMP).</summary>
    public static bool IsCompatibleIdentityColumn(this IReadOnlyProperty property)
        => property.IsCompatibleAutoIncrementColumn() || property.IsCompatibleCurrentTimestampColumn();

    /// <summary>Whether the column can be AUTO_INCREMENT: an integer.</summary>
    public static bool IsCompatibleAutoIncrementColumn(this IReadOnlyProperty property)
        => ClrType(property) is { } type
           && ((type == typeof(byte)) || (type == typeof(sbyte)) || (type == typeof(short)) || (type == typeof(ushort))
               || (type == typeof(int)) || (type == typeof(uint)) || (type == typeof(long)) || (type == typeof(ulong)));

    /// <summary>Whether the column can default to CURRENT_TIMESTAMP: a DateTime or DateTimeOffset.</summary>
    public static bool IsCompatibleCurrentTimestampColumn(this IReadOnlyProperty property)
        => ClrType(property) is { } type && ((type == typeof(DateTime)) || (type == typeof(DateTimeOffset)));

    /// <summary>Whether the server can set the column on insert and update (<c>UseMySqlComputedColumn</c>): a date and time.</summary>
    public static bool IsCompatibleComputedColumn(this IReadOnlyProperty property)
        => property.IsCompatibleCurrentTimestampColumn();

    /// <summary>Sets the model's character set from a convention or data annotation, as Oracle's convention builder does.</summary>
    public static IConventionModelBuilder? HasCharSet(this IConventionModelBuilder modelBuilder, string? charSet, bool fromDataAnnotation = false)
    {
        if (!modelBuilder.CanSetCharSet(charSet, fromDataAnnotation))
        {
            return null;
        }

        modelBuilder.Metadata.SetOrRemoveAnnotation(MySqlModelOptionsExtensions.CharSetAnnotation, Checked(charSet), fromDataAnnotation);
        return modelBuilder;
    }

    /// <summary>Whether a convention or data annotation may set the model's character set.</summary>
    public static bool CanSetCharSet(this IConventionModelBuilder modelBuilder, string? charSet, bool fromDataAnnotation = false)
        => modelBuilder.CanSetAnnotation(MySqlModelOptionsExtensions.CharSetAnnotation, charSet, fromDataAnnotation);

    // An integer identity is the core's (AUTO_INCREMENT); a date and time's is CURRENT_TIMESTAMP, MySQL's own strategy.
    private static (bool? Identity, string? Strategy) Annotations(IReadOnlyProperty property, MySQLValueGenerationStrategy? value)
        => value switch
        {
            MySQLValueGenerationStrategy.IdentityColumn when MySqlModelOptionsExtensions.IsDateTime(property.ClrType)
                => (null, MySqlModelOptionsExtensions.IdentityColumnStrategy),
            MySQLValueGenerationStrategy.IdentityColumn => (true, null),
            MySQLValueGenerationStrategy.ComputedColumn => (null, MySqlModelOptionsExtensions.ComputedColumnStrategy),
            _ => (null, null)
        };

    private static MySQLValueGenerationStrategy? ParseStrategy(object? value)
        => value switch
        {
            MySQLValueGenerationStrategy strategy => strategy,
            MySqlModelOptionsExtensions.ComputedColumnStrategy => MySQLValueGenerationStrategy.ComputedColumn,
            MySqlModelOptionsExtensions.IdentityColumnStrategy => MySQLValueGenerationStrategy.IdentityColumn,
            string strategyName when Enum.TryParse<MySQLValueGenerationStrategy>(strategyName, ignoreCase: true, out var strategy) => strategy,
            int strategyValue when Enum.IsDefined(typeof(MySQLValueGenerationStrategy), strategyValue) => (MySQLValueGenerationStrategy)strategyValue,
            _ => null
        };

    private static string? StrategyName(MySQLValueGenerationStrategy? value)
        => value switch
        {
            MySQLValueGenerationStrategy.IdentityColumn => MySqlModelOptionsExtensions.IdentityColumnStrategy,
            MySQLValueGenerationStrategy.ComputedColumn => MySqlModelOptionsExtensions.ComputedColumnStrategy,
            _ => null
        };

    private static Type? ClrType(IReadOnlyProperty property)
    {
        var type = property.GetValueConverter()?.ProviderClrType ?? property.GetProviderClrType() ?? property.ClrType;
        return Nullable.GetUnderlyingType(type) ?? type;
    }

    private static bool HasNonBaseForeignKeyConstraint(IReadOnlyProperty property, in StoreObjectIdentifier storeObject)
    {
        var table = storeObject;
        return property.GetContainingForeignKeys().Any(foreignKey =>
            !IsBaseLinking(foreignKey)
            && StoreObjectIdentifier.Create(foreignKey.PrincipalEntityType, StoreObjectType.Table) is StoreObjectIdentifier principal
            && foreignKey.GetConstraintName(table, principal) is not null);
    }

    private static bool IsBaseLinking(IReadOnlyForeignKey foreignKey)
    {
        for (var baseType = foreignKey.DeclaringEntityType.BaseType; baseType is not null; baseType = baseType.BaseType)
        {
            if (baseType == foreignKey.PrincipalEntityType)
            {
                return true;
            }
        }

        return false;
    }

    private static string? Checked(string? name)
        => name == null ? null : MySqlModelOptionsExtensions.Name(name, nameof(name));

    private static DelegationModes ActualDelegation(DelegationModes? modes)
        => modes is null or DelegationModes.Default ? DelegationModes.ApplyToAll : modes.Value;

    private static string? CheckedGuidCollation(string? collation)
        => collation == string.Empty ? string.Empty : Checked(collation);

    private static string? LegacyColumnTypeOption(string? columnType, string keyword)
    {
        if (string.IsNullOrWhiteSpace(columnType))
        {
            return null;
        }

        var match = Regex.Match(columnType, $@"\b{keyword}\s+(?<name>[A-Za-z0-9_]+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? match.Groups["name"].Value : null;
    }

    private static string? Serialized(Dictionary<string, string>? options)
    {
        var validated = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in options ?? [])
        {
            MySqlTableOptions.Update(validated, name, value);
        }

        return MySqlTableOptions.Serialize(validated);
    }
}

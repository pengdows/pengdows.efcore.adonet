using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using pengdows.efcore.adonet.Metadata;

namespace pengdows.efcore.adonet.sqlite;

internal sealed class SqliteConventionSetBuilder(
    ProviderConventionSetBuilderDependencies dependencies,
    RelationalConventionSetBuilderDependencies relationalDependencies,
    IDatabaseCapabilities capabilities)
    : AdoNetConventionSetBuilder(dependencies, relationalDependencies, capabilities)
{
    public override ConventionSet CreateConventionSet()
    {
        var conventionSet = base.CreateConventionSet();
        conventionSet.Replace<SharedTableConvention>(new SqliteSharedTableConvention(Dependencies, RelationalDependencies));
        conventionSet.Replace<RuntimeModelConvention>(new SqliteRuntimeModelConvention(Dependencies, RelationalDependencies));
        conventionSet.Replace<StoreGenerationConvention>(new SqliteStoreGenerationConvention(Dependencies, RelationalDependencies));
        conventionSet.Replace<ValueGenerationConvention>(new SqliteValueGenerationConvention(Dependencies, RelationalDependencies));
        conventionSet.ModelFinalizingConventions.Add(new SqliteUnsignedEnumJsonConvention());
        return conventionSet;
    }
}

internal sealed class SqliteUnsignedEnumJsonConvention : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context)
    {
        foreach (var property in modelBuilder.Metadata.GetEntityTypes().SelectMany(entityType => entityType.GetDeclaredProperties()))
        {
            if (property.GetJsonValueReaderWriterTypeConfigurationSource() is null
                && (property.GetValueConverter()?.ProviderClrType ?? property.GetProviderClrType() ?? property.ClrType) == property.ClrType)
            {
                SetReaderWriter(property.ClrType, type => property.SetJsonValueReaderWriterType(type));
            }
            if (property.GetElementType() is { } element)
            {
                if (element.GetJsonValueReaderWriterTypeConfigurationSource() is null)
                {
                    SetReaderWriter(element.ClrType, type => element.SetJsonValueReaderWriterType(type));
                }
            }
        }

        static void SetReaderWriter(Type clrType, Action<Type?> setReaderWriter)
        {
            clrType = Nullable.GetUnderlyingType(clrType) ?? clrType;
            if (clrType.IsEnum && Enum.GetUnderlyingType(clrType) == typeof(ulong))
            {
                setReaderWriter(typeof(SqliteUInt64EnumJsonValueReaderWriter<>).MakeGenericType(clrType));
            }
            else if (clrType == typeof(DateTime))
            {
                setReaderWriter(typeof(SqliteJsonDateTimeReaderWriter));
            }
        }
    }
}

internal sealed class SqliteRuntimeModelConvention(
    ProviderConventionSetBuilderDependencies dependencies,
    RelationalConventionSetBuilderDependencies relationalDependencies)
    : RelationalRuntimeModelConvention(dependencies, relationalDependencies)
{
    protected override void ProcessPropertyAnnotations(
        Dictionary<string, object?> annotations,
        IProperty property,
        RuntimeProperty runtimeProperty,
        bool runtime)
    {
        base.ProcessPropertyAnnotations(annotations, property, runtimeProperty, runtime);
        annotations.Remove("Sqlite:Autoincrement");
        if (!runtime)
        {
            annotations.Remove(SqliteModelOptionsExtensions.SridAnnotation);
        }
    }
}

internal sealed class SqliteValueGenerationConvention(
    ProviderConventionSetBuilderDependencies dependencies,
    RelationalConventionSetBuilderDependencies relationalDependencies)
    : RelationalValueGenerationConvention(dependencies, relationalDependencies)
{
    public override void ProcessPropertyAnnotationChanged(
        IConventionPropertyBuilder propertyBuilder,
        string name,
        IConventionAnnotation? annotation,
        IConventionAnnotation? oldAnnotation,
        IConventionContext<IConventionAnnotation> context)
    {
        if (name == SqlitePropertyExtensions.ValueGenerationStrategyAnnotation)
        {
            propertyBuilder.ValueGenerated(GetValueGenerated(propertyBuilder.Metadata));
            return;
        }

        base.ProcessPropertyAnnotationChanged(propertyBuilder, name, annotation, oldAnnotation, context);
    }

    protected override ValueGenerated? GetValueGenerated(IConventionProperty property)
    {
        var storeObject = property.GetMappedStoreObjects(StoreObjectType.Table).FirstOrDefault();
        if (storeObject.Name is null)
        {
            return base.GetValueGenerated(property);
        }

        return base.GetValueGenerated(property)
            ?? (property.GetValueGenerationStrategy(storeObject) != SqliteValueGenerationStrategy.None ? ValueGenerated.OnAdd : null);
    }
}

internal sealed class SqliteStoreGenerationConvention(
    ProviderConventionSetBuilderDependencies dependencies,
    RelationalConventionSetBuilderDependencies relationalDependencies)
    : StoreGenerationConvention(dependencies, relationalDependencies)
{
    public override void ProcessPropertyAnnotationChanged(
        IConventionPropertyBuilder propertyBuilder,
        string name,
        IConventionAnnotation? annotation,
        IConventionAnnotation? oldAnnotation,
        IConventionContext<IConventionAnnotation> context)
    {
        if (annotation is null || oldAnnotation?.Value is not null)
        {
            return;
        }

        var fromDataAnnotation = annotation.GetConfigurationSource() != ConfigurationSource.Convention;
        switch (name)
        {
            case RelationalAnnotationNames.DefaultValue:
                if (propertyBuilder.HasValueGenerationStrategy(null, fromDataAnnotation) is null
                    && propertyBuilder.HasDefaultValue(null, fromDataAnnotation) is not null)
                {
                    context.StopProcessing();
                    return;
                }

                break;
            case RelationalAnnotationNames.DefaultValueSql:
                if (propertyBuilder.HasValueGenerationStrategy(null, fromDataAnnotation) is null
                    && propertyBuilder.HasDefaultValueSql(null, fromDataAnnotation) is not null)
                {
                    context.StopProcessing();
                    return;
                }

                break;
            case RelationalAnnotationNames.ComputedColumnSql:
                if (propertyBuilder.HasValueGenerationStrategy(null, fromDataAnnotation) is null
                    && propertyBuilder.HasComputedColumnSql(null, fromDataAnnotation) is not null)
                {
                    context.StopProcessing();
                    return;
                }

                break;
            case SqlitePropertyExtensions.ValueGenerationStrategyAnnotation:
                if ((propertyBuilder.HasDefaultValue(null, fromDataAnnotation) == null
                        || propertyBuilder.HasDefaultValueSql(null, fromDataAnnotation) == null
                        || propertyBuilder.HasComputedColumnSql(null, fromDataAnnotation) == null)
                        && propertyBuilder.HasValueGenerationStrategy(null, fromDataAnnotation) != null)
                {
                    context.StopProcessing();
                    return;
                }

                break;
        }

        base.ProcessPropertyAnnotationChanged(propertyBuilder, name, annotation, oldAnnotation, context);
    }

    protected override void Validate(IConventionProperty property, in StoreObjectIdentifier storeObject)
    {
        if (property.GetValueGenerationStrategyConfigurationSource() is not null
            && property.GetValueGenerationStrategy(storeObject) is { } strategy
            && strategy != SqliteValueGenerationStrategy.None)
        {
            if (property.TryGetDefaultValue(storeObject, out _))
            {
                Dependencies.ValidationLogger.Logger.LogWarning(
                    SqliteEventId.ConflictingValueGenerationStrategiesWarning,
                    "SQLite value-generation strategy '{Strategy}' conflicts with the default value configured for property '{Property}'.",
                    strategy,
                    property.Name);
            }

            if (property.GetDefaultValueSql(storeObject) is not null)
            {
                Dependencies.ValidationLogger.Logger.LogWarning(
                    SqliteEventId.ConflictingValueGenerationStrategiesWarning,
                    "SQLite value-generation strategy '{Strategy}' conflicts with the default SQL configured for property '{Property}'.",
                    strategy,
                    property.Name);
            }

            if (property.GetComputedColumnSql(storeObject) is not null)
            {
                Dependencies.ValidationLogger.Logger.LogWarning(
                    SqliteEventId.ConflictingValueGenerationStrategiesWarning,
                    "SQLite value-generation strategy '{Strategy}' conflicts with the computed SQL configured for property '{Property}'.",
                    strategy,
                    property.Name);
            }
        }

        base.Validate(property, storeObject);
    }
}

internal sealed class SqliteSharedTableConvention(
    ProviderConventionSetBuilderDependencies dependencies,
    RelationalConventionSetBuilderDependencies relationalDependencies)
    : SharedTableConvention(dependencies, relationalDependencies)
{
    protected override bool CheckConstraintsUniqueAcrossTables => false;
}

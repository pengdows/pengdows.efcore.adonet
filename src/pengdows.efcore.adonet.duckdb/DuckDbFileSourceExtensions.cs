using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;

namespace pengdows.efcore.adonet.duckdb;

/// <summary>Maps a keyless entity type to a DuckDB external-file query root.</summary>
public static class DuckDbFileSourceExtensions
{
    internal const string FunctionAnnotation = "AdoNet:DuckDB:FileSourceFunction";
    internal const string PathAnnotation = "AdoNet:DuckDB:FileSourcePath";
    /// <summary>Queries a Parquet file or glob through DuckDB's <c>read_parquet</c> table function.</summary>
    public static EntityTypeBuilder FromParquet(this EntityTypeBuilder entityTypeBuilder, string pathOrGlob)
        => Configure(entityTypeBuilder, "read_parquet", pathOrGlob);

    /// <summary>Queries a CSV file or glob through DuckDB's <c>read_csv</c> table function.</summary>
    public static EntityTypeBuilder FromCsv(this EntityTypeBuilder entityTypeBuilder, string pathOrGlob)
        => Configure(entityTypeBuilder, "read_csv", pathOrGlob);

    /// <summary>Queries a JSON file or glob through DuckDB's <c>read_json</c> table function.</summary>
    public static EntityTypeBuilder FromJsonFile(this EntityTypeBuilder entityTypeBuilder, string pathOrGlob)
        => Configure(entityTypeBuilder, "read_json", pathOrGlob);

    private static EntityTypeBuilder Configure(EntityTypeBuilder builder, string function, string pathOrGlob)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(pathOrGlob);

        var escaped = pathOrGlob.Replace("'", "''", StringComparison.Ordinal);
        builder.HasNoKey().ToSqlQuery($"SELECT * FROM {function}('{escaped}')");
        builder.Metadata.SetAnnotation(FunctionAnnotation, function);
        builder.Metadata.SetAnnotation(PathAnnotation, pathOrGlob);
        return builder;
    }
}

/// <summary>Declares that an entity is read from a DuckDB external file.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public abstract class DuckDBFileSourceAttribute(string function, string path) : Attribute
{
    /// <summary>The DuckDB table function used for the source.</summary>
    public string Function { get; } = function;
    /// <summary>The external file path or glob.</summary>
    public string Path { get; } = path;
}

/// <summary>Maps an entity to a Parquet file or glob.</summary>
public sealed class FromParquetAttribute(string path) : DuckDBFileSourceAttribute("read_parquet", path);

/// <summary>Maps an entity to a CSV file or glob.</summary>
public sealed class FromCsvAttribute(string path) : DuckDBFileSourceAttribute("read_csv", path);

/// <summary>Maps an entity to a JSON file or glob.</summary>
public sealed class FromJsonFileAttribute(string path) : DuckDBFileSourceAttribute("read_json", path);

/// <summary>Reads DuckDB external-file metadata configured by a builder or file-source attribute.</summary>
public static class DuckDBFileSourceMetadataExtensions
{
    /// <summary>Gets the configured DuckDB file table function, if any.</summary>
    public static string? GetDuckDBFileSourceFunction(this IReadOnlyEntityType entityType)
        => entityType.FindAnnotation(DuckDbFileSourceExtensions.FunctionAnnotation)?.Value as string;

    /// <summary>Gets the configured external file path or glob, if any.</summary>
    public static string? GetDuckDBFileSourcePath(this IReadOnlyEntityType entityType)
        => entityType.FindAnnotation(DuckDbFileSourceExtensions.PathAnnotation)?.Value as string;

    /// <summary>Gets the configured Parquet path, if this entity maps to Parquet.</summary>
    public static string? GetParquetPath(this IReadOnlyEntityType entityType)
        => entityType.GetDuckDBFileSourceFunction() == "read_parquet" ? entityType.GetDuckDBFileSourcePath() : null;
}

internal sealed class DuckDbFileSourceConventionPlugin : IConventionSetPlugin
{
    public ConventionSet ModifyConventions(ConventionSet conventionSet)
    {
        conventionSet.ModelFinalizingConventions.Add(new DuckDbFileSourceConvention());
        return conventionSet;
    }
}

internal sealed class DuckDbFileSourceConvention : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
        {
            var source = entityType.ClrType.GetCustomAttributes(typeof(DuckDBFileSourceAttribute), inherit: false)
                .Cast<DuckDBFileSourceAttribute>().SingleOrDefault();
            if (source is null)
            {
                continue;
            }

            ArgumentException.ThrowIfNullOrWhiteSpace(source.Path);
            var escaped = source.Path.Replace("'", "''", StringComparison.Ordinal);
            entityType.SetAnnotation(DuckDbFileSourceExtensions.FunctionAnnotation, source.Function);
            entityType.SetAnnotation(DuckDbFileSourceExtensions.PathAnnotation, source.Path);
            entityType.SetAnnotation("Relational:SqlQuery", $"SELECT * FROM {source.Function}('{escaped}')");
            entityType.SetAnnotation("Relational:IsKeyless", true);
        }
    }
}

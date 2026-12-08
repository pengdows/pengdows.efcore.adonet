using System.Globalization;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace pengdows.efcore.adonet.duckdb;

public sealed class DuckDbDialect : AdoNetDialect
{
    public static readonly DuckDbDialect Instance = new();

    private DuckDbDialect()
    {
    }

    public override string Name => "DuckDB";
    public override ISqlDialect Sql { get; } = new DuckDbSql();
    public override ITypeMappingDialect TypeMappings { get; } = new DuckDbTypeMappings();
    public override pengdows.efcore.adonet.Scaffolding.SchemaReader SchemaReader { get; } = new DuckDbSchemaReader();
    public override IDatabaseCapabilities Capabilities { get; } = new DatabaseCapabilities
    {
        SupportsMultipleStatementsPerCommand = true,
        DefaultMaxBatchSize = 128,
        MaxParametersPerCommand = 65535,
        // DuckDB.NET 1.5.6.1 returns a BLOB only as a stream; GetFieldValue<byte[]> throws InvalidCastException. Fixed
        // upstream, unreleased: https://github.com/Giorgi/DuckDB.NET/pull/384
        ReadsBinaryAsStream = true
    };

    public override void ConfigureServices(IServiceCollection services)
    {
        new EntityFrameworkRelationalServicesBuilder(services)
            .TryAdd<IMigrationsSqlGenerator, DuckDbMigrationsSqlGenerator>()
            .TryAdd<Microsoft.EntityFrameworkCore.Update.IUpdateSqlGenerator, DuckDbStructUpdateSqlGenerator>()
            .TryAdd<Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure.IConventionSetPlugin, DuckDbStructConventionPlugin>()
            .TryAdd<Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure.IConventionSetPlugin, DuckDbFileSourceConventionPlugin>()
            .TryAdd<Microsoft.EntityFrameworkCore.Query.IQuerySqlGeneratorFactory, DuckDbStructQuerySqlGeneratorFactory>()
            .TryAdd<Microsoft.EntityFrameworkCore.Storage.IRelationalTypeMappingSourcePlugin, DuckDbListTypeMappingSourcePlugin>()
            .TryAdd<Microsoft.EntityFrameworkCore.Storage.IRelationalTypeMappingSourcePlugin, DuckDbStructTypeMappingSourcePlugin>()
            .TryAdd<Microsoft.EntityFrameworkCore.Query.IMethodCallTranslatorPlugin, DuckDbMethodCallTranslatorPlugin>()
            .TryAdd<Microsoft.EntityFrameworkCore.Query.IAggregateMethodCallTranslatorPlugin, DuckDbAggregateTranslatorPlugin>();

        // Registered before EF's defaults, which TryAdd then leaves alone: the decorator wraps EF's own builder.
        services.AddScoped<IRawSqlCommandBuilder>(sp => new DuckDbRawSqlCommandBuilder(
            (IRawSqlCommandBuilder)ActivatorUtilities.CreateInstance(sp, DuckDbRawSqlCommandBuilder.InnerType)));
        services.AddSingleton<IInterceptor, DuckDbRawSqlInterceptor>();
    }
}

internal sealed class DuckDbSql : AnsiSqlDialect
{
    public override string StartTransactionStatement => "START TRANSACTION;";

    // DuckDB declares a foreign key only in CREATE TABLE, after the tables it refers to, so two tables that refer to each other
    // can't be created with their keys.
    public override bool SupportsForeignKeyCycles => false;

    // DuckDB.NET accepts only these: Serializable and the rest are refused, not remapped.
    public override IReadOnlySet<System.Data.IsolationLevel> SupportedIsolationLevels { get; } =
        new HashSet<System.Data.IsolationLevel> { System.Data.IsolationLevel.Unspecified, System.Data.IsolationLevel.Snapshot };

    public override bool SupportsStoredProcedures => false;
    public override bool SupportsNullOrderingClauses => true;

    // A file with its .wal; :memory: (or no path) exists while open.
    public override DatabaseLifecycle Databases { get; } = DatabaseLifecycle.File(
        "Data Source",
        [".wal"],
        isInMemory: b => (Convert.ToString(b.TryGetValue("Data Source", out var path) ? path : null, CultureInfo.InvariantCulture) is not { Length: > 0 } text)
            || text.StartsWith(":memory:", StringComparison.OrdinalIgnoreCase),
        // One writer at a time, any number of readers: migrations take the database's lock file.
        singleWriter: true);

    public override string ParameterMarker => "$";
    public override bool ParameterNameIncludesMarker => false;
    public override PagingSyntax Paging { get; } = PagingSyntax.LimitOffset().WithValueLimitsOnly();
    public override FunctionSyntax Functions { get; } = new DuckDbFunctions();
    public override string CurrentSchema => "current_schema()";

    // DuckDB has no savepoints.
    public override SavepointSyntax? Savepoints => null;

    public override JsonSyntax Json => DuckDbJson.Syntax;
}

/// <summary>
///     DuckDB's JSON type and its json extension: a value as text with json_extract_string, a fragment with json_extract, and
///     an array's elements as the rows of json_each (its key the position, as text). DuckDB has no function to set a value
///     inside a document, so a JSON property changed alone can't be saved in place (<see cref="JsonSyntax.Set" /> is null).
///     Behaviour reference (not copied):
///     https://github.com/skuirrels/DuckDB.EFCoreProvider/tree/f49a8c3e25f28055ad139383d25e09cede39c6f8/src/DuckDB.EFCoreProvider/Query
/// </summary>
internal static class DuckDbJson
{
    public static JsonSyntax Syntax { get; } = new(
        "JSON",
        "json_extract_string({0}, {1})",
        "json_extract({0}, {1})",
        "CAST(json_extract_string({0}, {1}) AS {2})",
        "CAST(json_extract({0}, {1}) AS BOOLEAN)",
        "from_base64(json_extract_string({0}, {1}))",
        "({0} || {1})",
        set: null,
        "CAST({0} AS JSON)")
    {
        ArrayElements = "(SELECT CAST(\"key\" AS INTEGER) AS {1}, CAST(json_extract_string(\"value\", '$') AS {3}) AS {2} FROM json_each({0}))",
        ArrayElementsTextType = "VARCHAR",
        ArrayElementsBinaryValue = "from_base64({0})"
    };
}

/// <summary>
///     A TIMESTAMPTZ holds an instant, whose parts EXTRACT takes in the session's time zone; DuckDB.NET reads it back at UTC,
///     so its parts are taken at UTC.
/// </summary>
internal sealed class DuckDbFunctions : FunctionSyntax
{
    public override string? RegexIsMatch => "regexp_matches({0}, {1})";
    public override string? NewGuid => "uuidv4()";
    public override string? NewGuidV7 => "uuidv7()";

    // date_diff counts the unit's boundaries crossed; it has no tick, and nanoseconds only for TIMESTAMP_NS, which this
    // provider doesn't map.
    public override string? DateDiff(DateDiffUnit unit)
        => unit is DateDiffUnit.Tick or DateDiffUnit.Nanosecond ? null : "DATE_DIFF('" + unit.ToString().ToLowerInvariant() + "', {0}, {1})";

    // CURRENT_TIMESTAMP is an instant shown in the session's time zone; AT TIME ZONE 'UTC' gives its UTC timestamp.
    public override string? UtcNow => "(CURRENT_TIMESTAMP AT TIME ZONE 'UTC')";

    // trim/ltrim/rtrim(string, characters) remove any of the characters.
    public override string? TrimCharacters => "TRIM({0}, {1})";
    public override string? PadLeft => "CASE WHEN LENGTH({0}) >= {1} THEN {0} ELSE LPAD({0}, {1}, {2}) END";
    public override string? PadRight => "CASE WHEN LENGTH({0}) >= {1} THEN {0} ELSE RPAD({0}, {1}, {2}) END";
    public override string? TrimStartCharacters => "LTRIM({0}, {1})";
    public override string? TrimEndCharacters => "RTRIM({0}, {1})";

    // ^ is exponentiation in DuckDB; xor() is exclusive or. Behaviour reference (not copied):
    // https://github.com/skuirrels/DuckDB.EFCoreProvider/blob/f49a8c3e25f28055ad139383d25e09cede39c6f8/src/DuckDB.EFCoreProvider/Query/Internal/DuckDBSqlTranslatingExpressionVisitor.cs
    public override string? BitwiseAnd => "{0} & {1}";
    public override string? BitwiseOr => "{0} | {1}";
    public override string? BitwiseNot => "~{0}";
    public override string? ExclusiveOr => "xor({0}, {1})";

    // The % operator, as the database's EF Core provider writes it.
    public override string? Modulo => null;

    // DuckDB's / rounds integer operands; // truncates toward zero, matching C# integer division.
    public override string? IntegerDivide => "{0} // {1}";

    public override string? OffsetDateTime => "({0} AT TIME ZONE 'UTC')";
}

internal sealed class DuckDbTypeMappings : AnsiTypeMappings
{
    // DuckDB.NET 1.5.6.1 converts a parameter whose type the statement doesn't fix by its DbType. It has no conversion for
    // Decimal or DateTime2, sending such a value as the current culture's text; Currency and DateTime are its own for decimal
    // and DateTime (https://github.com/Giorgi/DuckDB.NET/pull/382). A Time-typed TimeSpan is made a time of day, refusing a
    // negative span or one of a day or more; any other TimeSpan is an INTERVAL, which is its store type here.
    public override System.Data.DbType ParameterDbType(Type clrType, System.Data.DbType standard)
        => clrType == typeof(decimal) ? System.Data.DbType.Currency
            : clrType == typeof(TimeSpan) ? System.Data.DbType.Object
            : standard;

    public override System.Data.DbType DateTimeDbType
        => System.Data.DbType.DateTime;

    public override string? GetStoreType(Type clrType)
        => clrType == typeof(byte[]) ? "BLOB" : base.GetStoreType(clrType);

    // A blob constant is a string of \xHH escapes cast to BLOB; TIMESTAMP '...' would drop an offset.
    public override string FormatLiteral(object value, string storeType, string literal)
        => value switch
        {
            byte[] bytes => "'" + string.Concat(bytes.Select(b => @"\x" + b.ToString("X2", CultureInfo.InvariantCulture))) + "'::BLOB",
            DateTimeOffset offset => "TIMESTAMPTZ '" + offset.ToString(@"yyyy\-MM\-dd HH\:mm\:ss.FFFFFFzzz", CultureInfo.InvariantCulture) + "'",
            _ => literal
        };

    // BLOB takes no length.
    public override string? GetStoreType(Type clrType, StoreTypeFacets facets)
        => clrType == typeof(byte[]) ? null : base.GetStoreType(clrType, facets);
}

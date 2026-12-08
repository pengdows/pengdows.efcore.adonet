using System.Data;
using System.Globalization;
using Npgsql;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using pengdows.efcore.adonet.Bulk;
using pengdows.efcore.adonet.Migrations;

namespace pengdows.efcore.adonet.postgresql;

public sealed class PostgreSqlDialect : AdoNetDialect
{
    public override pengdows.efcore.adonet.Scaffolding.SchemaReader SchemaReader => PostgreSqlSchemaReader.Instance;

    public static readonly PostgreSqlDialect Instance = new();

    private PostgreSqlDialect()
    {
    }

    public override string Name => "PostgreSQL";
    public override ISqlDialect Sql { get; } = new PostgreSqlSql();
    public override ITypeMappingDialect TypeMappings { get; } = new PostgreSqlTypeMappings();
    public override IDatabaseCapabilities Capabilities { get; } = new DatabaseCapabilities
    {
        SupportsMultipleStatementsPerCommand = true,
        DefaultMaxBatchSize = 128,
        MaxParametersPerCommand = 65535,
        // NAMEDATALEN - 1; longer names are truncated by the server, which can make two names one.
        MaxIdentifierLength = 63,
        // The driver enlists in a TransactionScope. Behaviour reference (not copied):
        // https://github.com/npgsql/efcore.pg/blob/v10.0.3/src/EFCore.PG/Storage/Internal/NpgsqlRelationalConnection.cs
        SupportsAmbientTransactions = true
    };

    public override void ConfigureServices(IServiceCollection services)
    {
        new EntityFrameworkRelationalServicesBuilder(services)
            .TryAdd<IMigrationsSqlGenerator, PostgreSqlMigrationsSqlGenerator>();
        new EntityFrameworkRelationalServicesBuilder(services)
            .TryAdd<Microsoft.EntityFrameworkCore.Migrations.IHistoryRepository, PostgreSqlHistoryRepository>();
        services.TryAddScoped<IAdoNetBulkLoader, PostgreSqlBulkLoader>();
        new EntityFrameworkRelationalServicesBuilder(services)
            .TryAdd<Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor, PostgreSqlIntervalReaderInterceptor>()
            .TryAdd<Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure.IProviderConventionSetBuilder, PostgreSqlConventionSetBuilder>()
            .TryAdd<Microsoft.EntityFrameworkCore.Storage.IRelationalTypeMappingSourcePlugin, PostgreSqlXidTypeMappingPlugin>()
            .TryAdd<Microsoft.EntityFrameworkCore.Storage.IRelationalTypeMappingSourcePlugin, PostgreSqlProviderTypeMappingPlugin>()
            .TryAdd<Microsoft.EntityFrameworkCore.Query.IMethodCallTranslatorPlugin, PostgreSqlDbFunctionsTranslatorPlugin>()
            .TryAdd<Microsoft.EntityFrameworkCore.Metadata.IRelationalAnnotationProvider, PostgreSqlAnnotationProvider>()
            .TryAdd<Microsoft.EntityFrameworkCore.Query.IEvaluatableExpressionFilterPlugin, PostgreSqlEvaluatableExpressionFilterPlugin>();
    }
}

internal sealed class PostgreSqlDmlSyntax : DmlSyntax
{
    public static PostgreSqlDmlSyntax Instance { get; } = new();

    private PostgreSqlDmlSyntax()
    {
    }

    public override bool TryGenerateUpdate(IQuerySqlWriter sql, Microsoft.EntityFrameworkCore.Query.SqlExpressions.UpdateExpression update)
    {
        var select = update.SelectExpression;
        if (select.Tables.Count == 0
            || select.Offset != null
            || select.Limit != null
            || select.Having != null
            || select.Orderings.Count != 0
            || select.GroupBy.Count != 0
            || select.Projection.Count != 0)
        {
            return false;
        }

        var tables = new List<Microsoft.EntityFrameworkCore.Query.SqlExpressions.TableExpressionBase>();
        var predicates = new List<Microsoft.EntityFrameworkCore.Query.SqlExpressions.SqlExpression>();
        foreach (var table in select.Tables)
        {
            switch (table)
            {
                case Microsoft.EntityFrameworkCore.Query.SqlExpressions.TableExpression tableExpression
                    when tableExpression.Alias == update.Table.Alias:
                    break;
                case Microsoft.EntityFrameworkCore.Query.SqlExpressions.InnerJoinExpression innerJoin:
                    predicates.Add(innerJoin.JoinPredicate);
                    if (innerJoin.Table.Alias != update.Table.Alias)
                    {
                        tables.Add(innerJoin.Table);
                    }

                    break;
                case Microsoft.EntityFrameworkCore.Query.SqlExpressions.CrossJoinExpression crossJoin:
                    if (crossJoin.Table.Alias != update.Table.Alias)
                    {
                        tables.Add(crossJoin.Table);
                    }

                    break;
                case Microsoft.EntityFrameworkCore.Query.SqlExpressions.TableExpression tableExpression:
                    tables.Add(tableExpression);
                    break;
                default:
                    throw new NotSupportedException(
                        "PostgreSQL ExecuteUpdate supports only inner and cross joins when the target is also read.");
            }
        }

        sql.Append("UPDATE ").AppendIdentifier(update.Table.Name, update.Table.Schema)
            .Append(" AS ").AppendIdentifier(update.Table.Alias);
        AppendSetters(sql, update, qualified: false);

        if (tables.Count > 0)
        {
            sql.AppendLine().Append("FROM ");
            for (var i = 0; i < tables.Count; i++)
            {
                if (i > 0)
                {
                    sql.Append(", ");
                }

                sql.Visit(tables[i]);
            }
        }

        if (select.Predicate != null || predicates.Count > 0)
        {
            sql.AppendLine().Append("WHERE ");
            var first = true;
            foreach (var predicate in predicates)
            {
                if (!first)
                {
                    sql.Append(" AND ");
                }

                sql.Visit(predicate);
                first = false;
            }

            if (select.Predicate != null)
            {
                if (!first)
                {
                    sql.Append(" AND ");
                }

                sql.Visit(select.Predicate);
            }
        }

        return true;
    }
}

internal sealed class PostgreSqlSql : AnsiSqlDialect
{
    public override DmlSyntax Dml { get; } = PostgreSqlDmlSyntax.Instance;
    public override bool SupportsNullOrderingClauses => true;

    // PostgreSQL needs the cast on an inet parameter: the driver's text would otherwise be compared as text.
    public override string? ParameterCast(string storeType)
        => string.Equals(storeType, "inet", StringComparison.OrdinalIgnoreCase) ? "::inet" : null;

    // PostGIS's geometry is EWKB: the driver writes it as bytes, which PostgreSQL casts to geometry implicitly, and reads it as
    // bytes through CAST(... AS bytea), since the driver can't read the geometry type itself. PostGIS's ST_ functions are the
    // ISO SQL/MM names the default function templates use.
    public override SpatialSyntax? Spatial { get; } = new()
    {
        Binary = SpatialBinary.Ewkb,
        FromText = "ST_GeomFromText({0}, {1})",
        StoreType = _ => "geometry",
        ReadAs = "CAST({0} AS bytea)",
        // PostGIS names these as its own; the ISO names don't cover them.
        Functions = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["UnaryUnion"] = "ST_UnaryUnion({0})",
            ["Reverse"] = "ST_Reverse({0})",
            ["Normalized"] = "ST_Normalize({0})"
        }
    };

    // Through the postgres database; WITH (FORCE) ends other sessions (PostgreSQL 13+). Behaviour reference (not copied):
    // https://github.com/npgsql/efcore.pg/blob/v10.0.3/src/EFCore.PG/Storage/Internal/NpgsqlDatabaseCreator.cs
    public override DatabaseLifecycle Databases { get; } = DatabaseLifecycle.Server(
        "Database",
        "postgres",
        dropSql: ["DROP DATABASE {0} WITH (FORCE)"]);

    // The reserved words as Npgsql lists them, which is where the official provider takes them from too.
    private static readonly Lazy<HashSet<string>> ReservedWords = new(() =>
    {
        using var connection = new NpgsqlConnection();
        return connection.GetSchema("ReservedWords").Rows.Cast<DataRow>()
            .Select(r => (string)r["ReservedWord"])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    });

    // Unquoted names fold to lower case, so a name needs quotes unless it is lower-case letters, digits, _ and $ (not
    // starting with a digit or $) and no reserved word. Follows npgsql/efcore.pg's NpgsqlSqlGenerationHelper (PostgreSQL License).
    public override bool RequiresQuoting(string identifier)
        => (identifier.Length == 0)
            || !(IsLowerAscii(identifier[0]) || (identifier[0] == '_'))
            || identifier.Skip(1).Any(c => !(IsLowerAscii(c) || char.IsAsciiDigit(c) || (c == '_') || (c == '$')))
            || ReservedWords.Value.Contains(identifier);

    private static bool IsLowerAscii(char c)
        => c is >= 'a' and <= 'z';

    public override PagingSyntax Paging { get; } = PagingSyntax.LimitOffset();
    public override FunctionSyntax Functions { get; } = new PostgreSqlFunctions();
    public override JsonSyntax Json { get; } = PostgreSqlJson.Syntax;
    public override string CurrentSchema => "CURRENT_SCHEMA";
    // INFORMATION_SCHEMA.TABLES also lists the system catalogs, and an extension's tables (PostGIS's spatial_ref_sys) are not
    // the database's own: a table a CREATE EXTENSION made is an extension member (pg_depend's 'e').
    public override string HasTablesSql
        => "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES t WHERE t.TABLE_TYPE = 'BASE TABLE' "
            + "AND t.TABLE_SCHEMA NOT IN ('pg_catalog', 'information_schema') "
            + "AND NOT EXISTS (SELECT 1 FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace "
            + "JOIN pg_depend d ON d.objid = c.oid AND d.classid = 'pg_class'::regclass "
            + "WHERE n.nspname = t.TABLE_SCHEMA AND c.relname = t.TABLE_NAME AND d.deptype = 'e')";
}

internal sealed class PostgreSqlTypeMappings : AnsiTypeMappings
{
    // A uint row version is the xid every row's xmin system column holds (PostgreSqlRowVersionConvention names it).
    public override string? RowVersionStoreType(Type clrType)
        => clrType == typeof(uint) ? "xid" : null;

    // A timestamptz holds an instant: a DateTime (Npgsql writes it as UTC) as well as a DateTimeOffset.
    public override IReadOnlyList<Type> GetClrTypes(string storeTypeBase)
        => string.Equals(storeTypeBase, "TIMESTAMP WITH TIME ZONE", StringComparison.OrdinalIgnoreCase)
            ? [typeof(DateTimeOffset), typeof(DateTime)]
            : base.GetClrTypes(storeTypeBase);

    public override string? GetStoreType(Type clrType)
        => clrType == typeof(byte[]) ? "BYTEA" : base.GetStoreType(clrType);

    // X'..' is a bit string here; TIMESTAMP '...' would drop the offset; an interval in microseconds keeps sign and days.
    public override string FormatLiteral(object value, string storeType, string literal)
        => value switch
        {
            byte[] bytes => @"'\x" + Convert.ToHexString(bytes) + "'::bytea",
            DateTimeOffset offset => "TIMESTAMPTZ '" + offset.ToString(@"yyyy\-MM\-dd HH\:mm\:ss.FFFFFFzzz", CultureInfo.InvariantCulture) + "'",
            TimeSpan span => "INTERVAL '" + (span.Ticks / (TimeSpan.TicksPerMillisecond / 1000)).ToString(CultureInfo.InvariantCulture) + " microseconds'",
            _ => literal
        };

    // BYTEA takes no length.
    public override string? GetStoreType(Type clrType, StoreTypeFacets facets)
        => clrType == typeof(byte[]) ? null : base.GetStoreType(clrType, facets);
}

/// <summary>
///     ROUND with a number of places is only defined for numeric. A timestamptz holds an instant, whose parts EXTRACT takes in
///     the session's time zone; Npgsql reads it back at UTC, so its parts are taken at UTC.
/// </summary>
internal sealed class PostgreSqlFunctions : FunctionSyntax
{
    // ^ is exponentiation in PostgreSQL; # is exclusive or. Behaviour reference (not copied):
    // https://github.com/npgsql/efcore.pg/blob/v10.0.3/src/EFCore.PG/Query/Internal/NpgsqlQuerySqlGenerator.cs
    public override string? BitwiseAnd => "{0} & {1}";
    public override string? BitwiseOr => "{0} | {1}";
    public override string? BitwiseNot => "~{0}";
    public override string? ExclusiveOr => "{0} # {1}";

    // btrim/ltrim/rtrim(string, characters) remove any of the characters. Behaviour reference (not copied):
    // https://github.com/npgsql/efcore.pg/blob/v10.0.3/src/EFCore.PG/Query/ExpressionTranslators/Internal/NpgsqlStringMethodTranslator.cs
    // NOW() is an instant shown in the session's time zone; AT TIME ZONE 'UTC' gives its UTC timestamp. Behaviour reference
    // (not copied): https://github.com/npgsql/efcore.pg/blob/v10.0.3/src/EFCore.PG/Query/ExpressionTranslators/Internal/NpgsqlDateTimeMemberTranslator.cs
    public override string? UtcNow => "(NOW() AT TIME ZONE 'UTC')";

    public override string? TrimCharacters => "BTRIM({0}, {1})";
    public override string? PadLeft => "CASE WHEN CHAR_LENGTH({0}) >= {1} THEN {0} ELSE LPAD({0}, {1}, {2}) END";
    public override string? PadRight => "CASE WHEN CHAR_LENGTH({0}) >= {1} THEN {0} ELSE RPAD({0}, {1}, {2}) END";
    public override string? TrimStartCharacters => "LTRIM({0}, {1})";
    public override string? TrimEndCharacters => "RTRIM({0}, {1})";

    // The % operator, as the database's EF Core provider writes it.
    public override string? Modulo => null;

    public override string? OffsetDateTime => "({0} AT TIME ZONE 'UTC')";
    public override string? RoundDigits => "ROUND(CAST({0} AS numeric), {1})";
    public override string? UnixSeconds => "FLOOR(EXTRACT(EPOCH FROM {0}))";
    public override string? UnixMilliseconds => "FLOOR(EXTRACT(EPOCH FROM {0}) * 1000)";

    // PostgreSQL's interval arithmetic preserves fractional amounts and is the ISO-shaped
    // equivalent of the date/time arithmetic exposed by the shared EF translator.
    public override string? AddYears => "({0} + ({1} * INTERVAL '1 year'))";
    public override string? AddMonths => "({0} + ({1} * INTERVAL '1 month'))";
    public override string? AddDays => "({0} + ({1} * INTERVAL '1 day'))";
    public override string? AddMicroseconds => "({0} + ({1} * INTERVAL '1 microsecond'))";
    public override string? DateTimeAddTimeSpan => "({0} + {1})";
    public override string? DateTimeSubtractTimeSpan => "({0} - {1})";
    public override string? NextSequenceValue => "SELECT nextval({0})";

    public override string? DateDifference => "({0} - {1})";
    public override string? DateDifferenceTotalDays => "(EXTRACT(EPOCH FROM ({0} - {1})) / 86400.0)";
    public override string? TimeSpanTotalDays => "(EXTRACT(EPOCH FROM {0}) / 86400.0)";
    public override string? TimeOfDay => "CAST({0} AS time)";
    public override string? TimeSpanAdd => "({0} + {1})";
    public override string? TimeSpanSubtract => "({0} - {1})";
    public override string? TimeSpanHours => "EXTRACT(HOUR FROM {0})";
    public override string? TimeSpanMinutes => "EXTRACT(MINUTE FROM {0})";
    public override string? TimeSpanSeconds => "FLOOR(EXTRACT(SECOND FROM {0}))";
    public override string? TimeSpanMilliseconds => "FLOOR(EXTRACT(MILLISECONDS FROM {0}) % 1000)";
    public override string? TimeSpanMicroseconds => "EXTRACT(MICROSECONDS FROM {0}) % 1000";
    public override string? TimeSpanNanoseconds => "0";

    // A time of day: PostgreSQL's time keeps microseconds, so the sub-microsecond part is zero.
    public override string? Millisecond => "FLOOR(EXTRACT(MILLISECONDS FROM {0}) % 1000)";
    public override string? Microsecond => "EXTRACT(MICROSECONDS FROM {0}) % 1000";
    public override string? Nanosecond => "0";

    // Calendar parts and the current date and time. DayOfWeek counts Sunday as 0, as PostgreSQL's DOW does; DayNumber counts
    // days from 0001-01-01, which is day 0.
    public override string? DayOfYear => "CAST(EXTRACT(DOY FROM {0}) AS integer)";
    public override string? DayOfWeek => "CAST(EXTRACT(DOW FROM {0}) AS integer)";
    public override string? DateOf => "CAST({0} AS date)";
    public override string? DayNumber => "(CAST({0} AS date) - DATE '0001-01-01')";
    public override string? Now => "LOCALTIMESTAMP";
    public override string? Today => "CAST(CAST(LOCALTIMESTAMP AS date) AS timestamp)";
    public override string? OffsetNow => "CURRENT_TIMESTAMP";

    // A date at a time of day: the date's timestamp plus the time as an interval.
    public override string? DateAtTime => "(CAST({0} AS timestamp) + CAST({1} AS interval))";

    // IndexOf from a start: POSITION finds the value in the rest of the string, so its position is moved back into the whole
    // string, and zero stays zero (not found).
    public override string? PositionFrom
        => "(CASE WHEN POSITION({0} IN SUBSTRING({1} FROM {2})) = 0 THEN 0 "
           + "ELSE POSITION({0} IN SUBSTRING({1} FROM {2})) + {2} - 1 END)";

    // Regex.IsMatch is PostgreSQL's case-sensitive regular-expression match, as .NET's default is.
    public override string? RegexIsMatch => "({0} ~ {1})";
    public override string? TimeFromDateTime => "CAST({0} AS time)";
    public override string? TimeFromTimeSpan => "CAST({0} AS time)";

    // time + interval wraps past midnight, as TimeOnly.Add does; IsBetween wraps when its end is earlier than its start.
    public override string? AddTime => "(CAST({0} AS time) + {1})";
    public override string? TimeIsBetween => "(CASE WHEN {1} <= {2} THEN {0} >= {1} AND {0} < {2} ELSE {0} >= {1} OR {0} < {2} END)";

    // The math functions PostgreSQL has under other names, or by the same name with a different argument type.
    public override string? Atan2 => "ATAN2({0}, {1})";
    public override string? Log2 => "(LN({0}) / LN(2.0))";
    public override string? Sign => "SIGN({0})";
    public override string? Truncate => "TRUNC({0})";
    public override string? Degrees => "DEGREES({0})";
    public override string? Radians => "RADIANS({0})";
    public override string? Greatest => "GREATEST({0}, {1})";
    public override string? Least => "LEAST({0}, {1})";
    public override string? Asinh => "ASINH({0})";

    // Outside their domains PostgreSQL raises an error where .NET returns NaN; the error is kept, not a NaN that PostgreSQL orders above
    // every number. Recorded as an engine gap in the specification overrides.
    public override string? Acosh => "ACOSH({0})";
    public override string? Atanh => "ATANH({0})";

    // LOG(base, x) takes numerics; the change of base is taken over doubles, as .NET computes it.
    public override string? LogBase => "(LN(CAST({0} AS double precision)) / LN(CAST({1} AS double precision)))";
}

internal static class PostgreSqlJson
{
    public static JsonSyntax Syntax { get; } = new(
            "jsonb",
            "(jsonb_path_query_first({0}, CAST({1} AS jsonpath)) #>> '{}')",
            "jsonb_path_query_first({0}, CAST({1} AS jsonpath))",
            "CAST((jsonb_path_query_first({0}, CAST({1} AS jsonpath)) #>> '{}') AS {2})",
            "CAST((jsonb_path_query_first({0}, CAST({1} AS jsonpath)) #>> '{}') AS boolean)",
            "decode((jsonb_path_query_first({0}, CAST({1} AS jsonpath)) #>> '{}'), 'base64')",
            "({0} || {1})",
            "jsonb_set({0}, string_to_array(ltrim(regexp_replace(regexp_replace({1}, '^\\$\\.?', ''), '\\[([0-9]+)\\]', '.\\1', 'g'), '.'), '.'), to_jsonb({2}), true)",
            "CAST({0} AS jsonb)")
    {
        UsesBinaryDocument = true,
        ScalarValue = "(jsonb_build_array({0}) -> 0)",
        NullValue = "CAST('null' AS jsonb)",
        // The shared query generator supplies the table alias after this expression. Wrapping the
        // set-returning function gives PostgreSQL stable column names matching the shared JSON AST.
        // jsonb_array_elements returns jsonb. Extract the scalar text before casting it to the
        // element mapping; leaving e.value uncast makes predicates compare jsonb to INTEGER,
        // BOOLEAN, etc., which PostgreSQL correctly rejects.
        ArrayElements = "(SELECT CAST(e.value #>> '{}' AS {3}) AS {2}, e.ordinality AS {1} FROM jsonb_array_elements({0}) WITH ORDINALITY AS e(value))",
        ArrayElementsTextType = "{0}",
        ArrayElementsBinaryValue = "decode({0}, 'base64')",
        ConfigureParameter = ConfigureJsonParameter
    };

    // Npgsql's NpgsqlDbType is the jsonb parameter type. Reflection keeps the driver out of this assembly's references.
    private static void ConfigureJsonParameter(System.Data.Common.DbParameter parameter)
    {
        var property = parameter.GetType().GetProperty("NpgsqlDbType");
        if (property?.PropertyType.IsEnum != true)
        {
            return;
        }

        property.SetValue(parameter, Enum.Parse(property.PropertyType, "Jsonb", ignoreCase: false));
    }
}

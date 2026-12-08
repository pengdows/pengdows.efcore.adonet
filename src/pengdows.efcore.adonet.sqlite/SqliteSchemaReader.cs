using System.Globalization;
using System.Data.Common;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using pengdows.efcore.adonet.Scaffolding;

namespace pengdows.efcore.adonet.sqlite;

/// <summary>
///     SQLite catalog reader based on sqlite_master and the PRAGMA table-valued functions, reading what Microsoft's SQLite
///     model factory reads: AUTOINCREMENT keys, generated columns, unique constraints, descending and partial indexes, and
///     foreign keys naming no column (the principal's key). It reads no SpatiaLite or migrations bookkeeping table.
///     Behaviour reference (not copied):
///     https://github.com/dotnet/efcore/blob/v10.0.11/src/EFCore.Sqlite.Core/Scaffolding/Internal/SqliteDatabaseModelFactory.cs
/// </summary>
internal sealed class SqliteSchemaReader : SchemaReader
{
    public static readonly SqliteSchemaReader Instance = new();

    // Tables SpatiaLite's InitSpatialMetaData creates, and the migrations history and lock tables.
    private const string Bookkeeping =
        "'__EFMigrationsHistory', '__EFMigrationsLock', 'ElementaryGeometries', 'geometry_columns', 'geometry_columns_auth', "
        + "'geometry_columns_field_infos', 'geometry_columns_statistics', 'geometry_columns_time', 'spatial_ref_sys', "
        + "'spatial_ref_sys_aux', 'SpatialIndex', 'spatialite_history', 'sql_statements_log', 'vector_layers', "
        + "'vector_layers_auth', 'vector_layers_statistics', 'vector_layers_field_infos', 'views_geometry_columns', "
        + "'views_geometry_columns_auth', 'views_geometry_columns_field_infos', 'views_geometry_columns_statistics', "
        + "'virts_geometry_columns', 'virts_geometry_columns_auth', 'geom_cols_ref_sys', 'spatial_ref_sys_all', "
        + "'virts_geometry_columns_field_infos', 'virts_geometry_columns_statistics'";

    private static readonly Regex Autoincrement = new(@"\bAUTOINCREMENT\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public override bool ScaffoldsSchemas => false;
    public override bool KeepsConstraintNames => false;
    public override bool ReadsIndexFilters => true;

    public override DatabaseModel Read(DbConnection connection, DatabaseModelFactoryOptions options, ISqlDialect sql)
        => ReadCore(connection, options, sql, null);

    internal override DatabaseModel ReadWithLogger(DbConnection connection, DatabaseModelFactoryOptions options, ISqlDialect sql, ILogger? logger)
        => ReadCore(connection, options, sql, logger);

    private DatabaseModel ReadCore(DbConnection connection, DatabaseModelFactoryOptions options, ISqlDialect sql, ILogger? logger)
    {
        if (options.Schemas.Any())
        {
            logger?.LogWarning(Microsoft.EntityFrameworkCore.Diagnostics.SqliteEventId.SchemasNotSupportedWarning,
                "SQLite does not support schema selections; the schema selection will be ignored.");
        }

        var model = new DatabaseModel { DatabaseName = connection.Database, DefaultSchema = null };
        var wanted = options.Tables.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var tables = new Dictionary<string, DatabaseTable>(StringComparer.Ordinal);
        var autoincrement = new HashSet<string>(StringComparer.Ordinal);
        var createSqlByTable = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var row in Rows(connection,
                     "SELECT \"name\", \"type\", \"sql\" FROM \"sqlite_master\" WHERE \"type\" IN ('table', 'view') "
                     + "AND instr(\"name\", 'sqlite_') <> 1 AND \"name\" NOT IN (" + Bookkeeping + ") ORDER BY \"name\""))
        {
            var name = Text(row, "name")!;
            if ((wanted.Count > 0) && !wanted.Contains(name))
            {
                continue;
            }

            DatabaseTable table = string.Equals(Text(row, "type"), "view", StringComparison.OrdinalIgnoreCase)
                ? new DatabaseView()
                : new DatabaseTable();
            table.Database = model;
            table.Name = name;
            model.Tables.Add(table);
            tables.Add(name, table);
            createSqlByTable[name] = Text(row, "sql") ?? string.Empty;
            if ((table is not DatabaseView) && Autoincrement.IsMatch(WithoutQuotedText(Text(row, "sql") ?? "")))
            {
                autoincrement.Add(name);
            }
        }

        foreach (var requestedTable in options.Tables.Where(table => !tables.ContainsKey(table)))
        {
            logger?.LogWarning(Microsoft.EntityFrameworkCore.Diagnostics.SqliteEventId.MissingTableWarning,
                "The table '{Table}' was not found while scaffolding.", requestedTable);
        }

        var indexSql = Rows(connection, "SELECT \"name\", \"sql\" FROM \"sqlite_master\" WHERE \"type\" = 'index'")
            .Where(r => Text(r, "sql") != null)
            .ToDictionary(r => Text(r, "name")!, r => Text(r, "sql")!, StringComparer.Ordinal);

        foreach (var table in tables.Values)
        {
            ReadColumnsAndKey(connection, table, autoincrement.Contains(table.Name), createSqlByTable[table.Name]);
            if (table is not DatabaseView)
            {
                ReadIndexes(connection, table, indexSql);
            }
        }

        // Foreign keys last: one naming no column references its principal's key, which may be read after it.
        foreach (var table in tables.Values.Where(t => t is not DatabaseView))
        {
            ReadForeignKeys(connection, table, tables, logger);
        }

        var nullableKeys = tables.Values
            .SelectMany(t => t.PrimaryKey?.Columns ?? [])
            .Concat(tables.Values.SelectMany(t => t.ForeignKeys).SelectMany(fk => fk.PrincipalColumns))
            .Where(column => column.IsNullable)
            .Distinct();
        foreach (var column in nullableKeys)
        {
            column.IsNullable = false;
        }

        return model;
    }

    // hidden: 0 an ordinary column, 1 a virtual table's hidden one, 2 generated (virtual), 3 generated (stored).
    private static void ReadColumnsAndKey(DbConnection connection, DatabaseTable table, bool autoincrement, string createSql)
    {
        var keyColumns = new List<(long Position, DatabaseColumn Column)>();
        foreach (var row in Rows(connection, $"PRAGMA table_xinfo({Quote(table.Name)})"))
        {
            var hidden = Number(row, "hidden");
            if (hidden == 1)
            {
                continue;
            }

            var column = new DatabaseColumn
            {
                Table = table,
                Name = Text(row, "name")!,
                StoreType = Text(row, "type") is { Length: > 0 } type ? type : "TEXT",
                IsNullable = Number(row, "notnull") == 0,
                DefaultValueSql = Text(row, "dflt_value"),
                Collation = ColumnCollation(createSql, Text(row, "name")!),
                ComputedColumnSql = hidden is 2 or 3 ? GeneratedColumnExpression(createSql, Text(row, "name")!) : null,
                IsStored = hidden is 2 or 3 ? hidden == 3 : null
            };
            column.DefaultValue = ParseDefaultValue(column.StoreType, column.DefaultValueSql);
            table.Columns.Add(column);
            if (Number(row, "pk") is > 0 and var position)
            {
                keyColumns.Add((position, column));
            }
        }

        InferClrTypes(connection, table);
        foreach (var column in table.Columns)
        {
            column.DefaultValue = ParseDefaultValue(column.StoreType ?? "", column.DefaultValueSql, column["ClrType"] as Type);
        }

        if (keyColumns.Count == 0)
        {
            return;
        }

        var key = new DatabasePrimaryKey { Table = table, Name = $"PK_{table.Name}" };
        foreach (var (_, column) in keyColumns.OrderBy(k => k.Position))
        {
            key.Columns.Add(column);
        }

        table.PrimaryKey = key;

        // Only an INTEGER PRIMARY KEY can be AUTOINCREMENT; a plain rowid key is generated too, but by convention.
        if (autoincrement && (keyColumns.Count == 1) && string.Equals(keyColumns[0].Column.StoreType, "INTEGER", StringComparison.OrdinalIgnoreCase))
        {
            keyColumns[0].Column.ValueGenerated = ValueGenerated.OnAdd;
        }
    }

    private static void InferClrTypes(DbConnection connection, DatabaseTable table)
    {
        if (connection is not SqliteConnection)
        {
            return;
        }

        foreach (var column in table.Columns)
        {
            var storeType = column.StoreType?.Trim();
            if (string.IsNullOrEmpty(storeType))
            {
                continue;
            }
            var baseType = storeType.Split('(')[0].Trim();
            if (DeclaredClrType(baseType) is { } declaredClrType)
            {
                column["ClrType"] = declaredClrType;
            }

            var booleanType = baseType.Equals("BIT", StringComparison.OrdinalIgnoreCase)
                || baseType.Equals("BOOL", StringComparison.OrdinalIgnoreCase)
                || baseType.Equals("BOOLEAN", StringComparison.OrdinalIgnoreCase);
            var integerAffinity = baseType.Contains("INT", StringComparison.OrdinalIgnoreCase) || booleanType;
            var singleAffinity = baseType.Equals("SINGLE", StringComparison.OrdinalIgnoreCase);
            var textAffinity = baseType.Contains("TEXT", StringComparison.OrdinalIgnoreCase)
                || baseType.Contains("CHAR", StringComparison.OrdinalIgnoreCase)
                || baseType.Contains("CLOB", StringComparison.OrdinalIgnoreCase)
                || baseType.Contains("STRING", StringComparison.OrdinalIgnoreCase)
                || baseType.Contains("DATE", StringComparison.OrdinalIgnoreCase)
                || baseType.Contains("TIME", StringComparison.OrdinalIgnoreCase)
                || baseType.Contains("JSON", StringComparison.OrdinalIgnoreCase)
                || baseType.Contains("UUID", StringComparison.OrdinalIgnoreCase)
                || baseType.Contains("GUID", StringComparison.OrdinalIgnoreCase)
                || baseType.Equals("DECIMAL", StringComparison.OrdinalIgnoreCase)
                || baseType.Equals("NUMERIC", StringComparison.OrdinalIgnoreCase);
            if (!integerAffinity && !textAffinity && !singleAffinity)
            {
                continue;
            }

            var result = Rows(connection,
                $"SELECT typeof(max({Quote(column.Name)})) AS \"value_type\", min({Quote(column.Name)}) AS \"minimum\", max({Quote(column.Name)}) AS \"maximum\" FROM (SELECT {Quote(column.Name)} FROM {Quote(table.Name)} LIMIT 65537)")
                .FirstOrDefault();
            if (result is null
                || Text(result, "value_type") is not { } valueType
                || valueType.Equals("null", StringComparison.OrdinalIgnoreCase))
            {
                if (DeclaredClrType(baseType) is { } emptyClrType)
                {
                    column["ClrType"] = emptyClrType;
                }

                continue;
            }

            // SQLite allows a value to use any storage class regardless of the column's declared type.
            column["ClrType"] = null;

            if (singleAffinity && valueType.Equals("real", StringComparison.OrdinalIgnoreCase)
                && result["minimum"] is not null
                && result["maximum"] is not null)
            {
                var minimum = Convert.ToDouble(result["minimum"], CultureInfo.InvariantCulture);
                var maximum = Convert.ToDouble(result["maximum"], CultureInfo.InvariantCulture);
                column["ClrType"] = minimum >= -float.MaxValue && maximum <= float.MaxValue ? typeof(float) : typeof(double);
            }
            else if (integerAffinity && valueType.Equals("real", StringComparison.OrdinalIgnoreCase))
            {
                column["ClrType"] = typeof(double);
            }
            else if (integerAffinity && valueType.Equals("integer", StringComparison.OrdinalIgnoreCase)
                && result["minimum"] is not null
                && result["maximum"] is not null)
            {
                var minimum = Convert.ToInt64(result["minimum"], CultureInfo.InvariantCulture);
                var maximum = Convert.ToInt64(result["maximum"], CultureInfo.InvariantCulture);
                if (booleanType && minimum >= 0 && maximum <= 1)
                {
                    column["ClrType"] = typeof(bool);
                }
                else if (baseType.Equals("BIGINT", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("INT64", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("INTEGER64", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("LONG", StringComparison.OrdinalIgnoreCase))
                {
                    column["ClrType"] = typeof(long);
                }
                else if (baseType.Equals("SMALLINT", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("INT16", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("SHORT", StringComparison.OrdinalIgnoreCase))
                {
                    if (minimum >= short.MinValue && maximum <= short.MaxValue) column["ClrType"] = typeof(short);
                }
                else if (baseType.Equals("TINYINT", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("BYTE", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("UINT8", StringComparison.OrdinalIgnoreCase))
                {
                    if (minimum >= byte.MinValue && maximum <= byte.MaxValue) column["ClrType"] = typeof(byte);
                }
                else if (baseType.Equals("SBYTE", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("INT8", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("INTEGER8", StringComparison.OrdinalIgnoreCase))
                {
                    if (minimum >= sbyte.MinValue && maximum <= sbyte.MaxValue) column["ClrType"] = typeof(sbyte);
                }
                else if (baseType.Equals("USHORT", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("UINT16", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("SMALLUINT", StringComparison.OrdinalIgnoreCase))
                {
                    if (minimum >= ushort.MinValue && maximum <= ushort.MaxValue) column["ClrType"] = typeof(ushort);
                }
                else if (baseType.Equals("UINT", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("UINT32", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("UNSIGNEDINTEGER32", StringComparison.OrdinalIgnoreCase))
                {
                    if (minimum >= uint.MinValue && maximum <= uint.MaxValue) column["ClrType"] = typeof(uint);
                }
                else if (baseType.Equals("ULONG", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("UINT64", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("UNSIGNEDINTEGER64", StringComparison.OrdinalIgnoreCase)
                    || baseType.Equals("BIGUINT", StringComparison.OrdinalIgnoreCase))
                {
                    if (minimum >= 0) column["ClrType"] = typeof(ulong);
                }
                else if (booleanType)
                {
                    column["ClrType"] = minimum >= int.MinValue && maximum <= int.MaxValue ? typeof(int) : typeof(long);
                }
                else
                {
                    column["ClrType"] = minimum >= int.MinValue && maximum <= int.MaxValue ? typeof(int) : typeof(long);
                }

                if (column["ClrType"] is null)
                {
                    column["ClrType"] = minimum >= int.MinValue && maximum <= int.MaxValue ? typeof(int) : typeof(long);
                }
            }
            else if (textAffinity && valueType.Equals("blob", StringComparison.OrdinalIgnoreCase))
            {
                column["ClrType"] = typeof(byte[]);
            }
            else if (textAffinity && valueType.Equals("text", StringComparison.OrdinalIgnoreCase)
                && Text(result, "maximum") is { } maximumText)
            {
                var inferred = Regex.IsMatch(maximumText, @"^\d{4}-\d{2}-\d{2}$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1))
                    ? typeof(DateOnly)
                    : Regex.IsMatch(maximumText, @"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}(\.\d{1,7})?[-+]\d{2}:\d{2}$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1))
                        ? typeof(DateTimeOffset)
                        : Regex.IsMatch(maximumText, @"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}(\.\d{1,7})?$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1))
                            ? typeof(DateTime)
                            : Regex.IsMatch(maximumText, @"^-?\d+\.\d{1,28}$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1))
                                ? typeof(decimal)
                                : Guid.TryParse(maximumText, out _) ? typeof(Guid)
                                    : Regex.IsMatch(maximumText, @"^-?(\d+\.)?\d{2}:\d{2}:\d{2}(\.\d{1,7})?$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1))
                                        ? baseType.Equals("TIMEONLY", StringComparison.OrdinalIgnoreCase)
                                            && TimeOnly.TryParse(maximumText, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                                            ? typeof(TimeOnly)
                                            : typeof(TimeSpan)
                                        : typeof(string);
                column["ClrType"] = inferred;
            }
        }
    }

    private static Type? DeclaredClrType(string baseType)
    {
        var normalized = baseType.ToUpperInvariant();
        if (normalized is "BIT" or "BOOL" or "BOOLEAN" or "LOGICAL" or "YESNO") return typeof(bool);
        if (normalized is "TINYINT" or "UINT8" or "UNSIGNEDINTEGER8" or "BYTE") return typeof(byte);
        if (normalized is "SMALLINT" or "INT16" or "INTEGER16" or "SHORT") return typeof(short);
        if (normalized is "MEDIUMINT" or "INT" or "INT32" or "INTEGER" or "INTEGER32") return typeof(int);
        if (normalized is "INT8" or "INTEGER8" or "SBYTE" or "TINYSINT") return typeof(sbyte);
        if (normalized is "SMALLUINT" or "UINT16" or "UNSIGNEDINTEGER16" or "USHORT") return typeof(ushort);
        if (normalized is "MEDIUMUINT" or "UINT" or "UINT32" or "UNSIGNEDINTEGER32") return typeof(uint);
        if (normalized is "BIGUINT" or "UINT64" or "UNSIGNEDINTEGER" or "UNSIGNEDINTEGER64" or "ULONG") return typeof(ulong);
        if (normalized is "SINGLE") return typeof(float);
        if (normalized is "STRING" or "JSON" or "XML") return typeof(string);
        if (normalized is "DATEONLY") return typeof(DateOnly);
        if (normalized is "DATE" or "DATETIME" or "DATETIME2" or "SMALLDATE" or "TIMESTAMP") return typeof(DateTime);
        if (normalized is "DATETIMEOFFSET") return typeof(DateTimeOffset);
        if (normalized is "CURRENCY" or "DECIMAL" or "MONEY" or "SMALLMONEY" or "NUMBER" or "NUMERIC") return typeof(decimal);
        if (normalized is "GUID" or "UNIQUEIDENTIFIER" or "UUID") return typeof(Guid);
        if (normalized is "TIMEONLY") return typeof(TimeOnly);
        if (normalized is "TIME" or "TIMESPAN") return typeof(TimeSpan);
        return null;
    }

    private static object? ParseDefaultValue(string storeType, string? defaultSql, Type? inferredClrType = null)
    {
        if (defaultSql is null)
        {
            return null;
        }

        var value = defaultSql.Trim();
        while (value.Length >= 2 && value[0] == '(' && value[^1] == ')')
        {
            value = value[1..^1].Trim();
        }

        if (string.Equals(value, "NULL", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var unquoted = value.Length >= 2 && value[0] == '\'' && value[^1] == '\''
            ? value[1..^1].Replace("''", "'", StringComparison.Ordinal)
            : value;
        if (inferredClrType == typeof(decimal) && decimal.TryParse(unquoted, NumberStyles.Float, CultureInfo.InvariantCulture, out var inferredDecimal))
        {
            return inferredDecimal;
        }
        if (inferredClrType == typeof(Guid) && Guid.TryParse(unquoted, out var inferredGuid))
        {
            return inferredGuid;
        }
        if (inferredClrType == typeof(DateOnly) && DateOnly.TryParse(unquoted, CultureInfo.InvariantCulture, out var inferredDateOnly))
        {
            return inferredDateOnly;
        }
        if (inferredClrType == typeof(DateTime) && DateTime.TryParse(unquoted, CultureInfo.InvariantCulture, DateTimeStyles.None, out var inferredDateTime))
        {
            return inferredDateTime;
        }
        if (inferredClrType == typeof(DateTimeOffset) && DateTimeOffset.TryParse(unquoted, CultureInfo.InvariantCulture, DateTimeStyles.None, out var inferredDateTimeOffset))
        {
            return inferredDateTimeOffset;
        }
        if (inferredClrType == typeof(TimeOnly) && TimeOnly.TryParse(unquoted, CultureInfo.InvariantCulture, DateTimeStyles.None, out var inferredTimeOnly))
        {
            return inferredTimeOnly;
        }
        if (inferredClrType == typeof(TimeSpan) && TimeSpan.TryParse(unquoted, CultureInfo.InvariantCulture, out var inferredTimeSpan))
        {
            return inferredTimeSpan;
        }
        if (inferredClrType == typeof(float) && float.TryParse(unquoted, NumberStyles.Float, CultureInfo.InvariantCulture, out var inferredSingle))
        {
            return inferredSingle;
        }
        if (inferredClrType == typeof(double) && double.TryParse(unquoted, NumberStyles.Float, CultureInfo.InvariantCulture, out var inferredDouble))
        {
            return inferredDouble;
        }
        if (inferredClrType is { } integerType
            && (integerType == typeof(byte) || integerType == typeof(sbyte) || integerType == typeof(short)
                || integerType == typeof(ushort) || integerType == typeof(int) || integerType == typeof(uint)
                || integerType == typeof(long) || integerType == typeof(ulong))
            && long.TryParse(unquoted, NumberStyles.Integer, CultureInfo.InvariantCulture, out var inferredInteger))
        {
            try
            {
                return Convert.ChangeType(inferredInteger, integerType, CultureInfo.InvariantCulture);
            }
            catch (OverflowException)
            {
                return null;
            }
        }

        var normalizedType = storeType.Split('(')[0].Trim();
        if ((normalizedType.Equals("DATE", StringComparison.OrdinalIgnoreCase)
                || normalizedType.Equals("DATETIME", StringComparison.OrdinalIgnoreCase)
                || normalizedType.Equals("DATETIME2", StringComparison.OrdinalIgnoreCase)
                || normalizedType.Equals("DATETIMEOFFSET", StringComparison.OrdinalIgnoreCase)
                || normalizedType.Equals("TIMESTAMP", StringComparison.OrdinalIgnoreCase))
            && value.Length >= 2 && value[0] == '\'' && value[^1] == '\'')
        {
            return null;
        }

        if (normalizedType.Equals("BOOLEAN", StringComparison.OrdinalIgnoreCase)
            || normalizedType.Equals("BOOL", StringComparison.OrdinalIgnoreCase)
            || normalizedType.Equals("BIT", StringComparison.OrdinalIgnoreCase))
        {
            if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var booleanInteger))
            {
                return booleanInteger != 0;
            }

            if (bool.TryParse(value, out var boolean))
            {
                return boolean;
            }
        }

        if (normalizedType.Contains("INT", StringComparison.OrdinalIgnoreCase)
            && long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
        {
            return integer;
        }

        if ((normalizedType.Equals("REAL", StringComparison.OrdinalIgnoreCase)
                || normalizedType.Equals("FLOAT", StringComparison.OrdinalIgnoreCase)
                || normalizedType.Equals("DOUBLE", StringComparison.OrdinalIgnoreCase))
            && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var real))
        {
            return real;
        }

        if ((normalizedType.Equals("NUMERIC", StringComparison.OrdinalIgnoreCase)
                || normalizedType.Equals("DECIMAL", StringComparison.OrdinalIgnoreCase))
            && decimal.TryParse(unquoted, NumberStyles.Float, CultureInfo.InvariantCulture, out var decimalValue))
        {
            return decimalValue;
        }

        if (value.Length >= 2 && value[0] == '\'' && value[^1] == '\'')
        {
            return value[1..^1].Replace("''", "'", StringComparison.Ordinal);
        }

        return null;
    }

    private static string? ColumnCollation(string createSql, string columnName)
    {
        var open = createSql.IndexOf('(');
        if (open < 0)
        {
            return null;
        }

        foreach (var definition in ColumnDefinitions(createSql, open + 1))
        {
            var position = SkipWhitespace(definition, 0);
            if (!string.Equals(ReadIdentifier(definition, ref position), columnName, StringComparison.Ordinal))
            {
                continue;
            }

            char? quoteEnd = null;
            while (position < definition.Length)
            {
                var current = definition[position];
                if (quoteEnd is { } endQuote)
                {
                    if (current == endQuote)
                    {
                        if ((position + 1 < definition.Length) && (definition[position + 1] == endQuote))
                        {
                            position += 2;
                            continue;
                        }

                        quoteEnd = null;
                    }

                    position++;
                    continue;
                }

                if ((current == '\'') || (current == '"') || (current == '`') || (current == '['))
                {
                    quoteEnd = current == '[' ? ']' : current;
                    position++;
                    continue;
                }

                if (ReadWord(definition, ref position, "COLLATE"))
                {
                    position = SkipWhitespace(definition, position);
                    return ReadIdentifier(definition, ref position);
                }

                position++;
            }

            return null;
        }

        return null;
    }

    private static string? GeneratedColumnExpression(string createSql, string columnName)
    {
        var open = createSql.IndexOf('(');
        if (open < 0)
        {
            return null;
        }

        foreach (var definition in ColumnDefinitions(createSql, open + 1))
        {
            var position = SkipWhitespace(definition, 0);
            var name = ReadIdentifier(definition, ref position);
            if (!string.Equals(name, columnName, StringComparison.Ordinal))
            {
                continue;
            }

            while (position < definition.Length)
            {
                position = SkipWhitespace(definition, position);
                if (!ReadWord(definition, ref position, "AS"))
                {
                    position++;
                    continue;
                }

                position = SkipWhitespace(definition, position);
                if (position >= definition.Length || definition[position] != '(')
                {
                    continue;
                }

                var expressionStart = ++position;
                var depth = 1;
                char? quoteEnd = null;
                while (position < definition.Length)
                {
                    var current = definition[position];
                    if (quoteEnd is { } endQuote)
                    {
                        if (current == endQuote)
                        {
                            if ((position + 1 < definition.Length) && (definition[position + 1] == endQuote))
                            {
                                position += 2;
                                continue;
                            }

                            quoteEnd = null;
                        }

                        position++;
                        continue;
                    }

                    quoteEnd = current switch
                    {
                        '\'' or '"' or '`' => current,
                        '[' => ']',
                        _ => null
                    };
                    if (quoteEnd != null)
                    {
                        position++;
                        continue;
                    }

                    if (current == '(')
                    {
                        depth++;
                    }
                    else if ((current == ')') && (--depth == 0))
                    {
                        return definition[expressionStart..position].Trim();
                    }

                    position++;
                }

                return null;
            }
        }

        return null;
    }

    private static IEnumerable<string> ColumnDefinitions(string sql, int start)
    {
        var segmentStart = start;
        var depth = 0;
        char? quoteEnd = null;
        for (var i = start; i < sql.Length; i++)
        {
            var current = sql[i];
            if (quoteEnd is { } endQuote)
            {
                if (current == endQuote)
                {
                    if ((i + 1 < sql.Length) && (sql[i + 1] == endQuote))
                    {
                        i++;
                        continue;
                    }

                    quoteEnd = null;
                }

                continue;
            }

            quoteEnd = current switch
            {
                '\'' or '"' or '`' => current,
                '[' => ']',
                _ => null
            };
            if (quoteEnd != null)
            {
                continue;
            }

            if (current == '(')
            {
                depth++;
            }
            else if (current == ')')
            {
                if (depth == 0)
                {
                    yield return sql[segmentStart..i];
                    yield break;
                }

                depth--;
            }
            else if ((current == ',') && (depth == 0))
            {
                yield return sql[segmentStart..i];
                segmentStart = i + 1;
            }
        }
    }

    private static string? ReadIdentifier(string text, ref int position)
    {
        if (position >= text.Length)
        {
            return null;
        }

        var opening = text[position];
        var closing = opening switch { '[' => ']', '"' or '`' => opening, _ => '\0' };
        if (closing != '\0')
        {
            position++;
            var builder = new StringBuilder();
            while (position < text.Length)
            {
                var current = text[position++];
                if (current != closing)
                {
                    builder.Append(current);
                    continue;
                }

                if ((position < text.Length) && (text[position] == closing))
                {
                    builder.Append(closing);
                    position++;
                    continue;
                }

                return builder.ToString();
            }

            return null;
        }

        var start = position;
        while ((position < text.Length) && !char.IsWhiteSpace(text[position]) && (text[position] != ','))
        {
            position++;
        }

        return position == start ? null : text[start..position];
    }

    private static int SkipWhitespace(string text, int position)
    {
        while ((position < text.Length) && char.IsWhiteSpace(text[position]))
        {
            position++;
        }

        return position;
    }

    private static bool ReadWord(string text, ref int position, string word)
    {
        if ((position + word.Length > text.Length)
            || !text.AsSpan(position, word.Length).Equals(word, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var end = position + word.Length;
        if ((end < text.Length) && (char.IsLetterOrDigit(text[end]) || (text[end] == '_')))
        {
            return false;
        }

        position = end;
        return true;
    }

    // origin: 'pk' the primary key (read from the columns), 'u' a UNIQUE constraint, 'c' a CREATE INDEX.
    private static void ReadIndexes(DbConnection connection, DatabaseTable table, Dictionary<string, string> indexSql)
    {
        foreach (var indexRow in Rows(connection, $"PRAGMA index_list({Quote(table.Name)})"))
        {
            var origin = Text(indexRow, "origin");
            if (string.Equals(origin, "pk", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var name = Text(indexRow, "name")!;
            var keys = Rows(connection, $"PRAGMA index_xinfo({Quote(name)})")
                .Where(r => Number(r, "key") == 1)
                .OrderBy(r => Number(r, "seqno"))
                .Select(r => (Column: table.Columns.FirstOrDefault(c => c.Name == Text(r, "name")), Descending: Number(r, "desc") != 0))
                .ToList();
            if (keys.Any(k => k.Column == null))
            {
                // An index on an expression has no column to scaffold.
                continue;
            }

            if (string.Equals(origin, "u", StringComparison.OrdinalIgnoreCase))
            {
                var unique = new DatabaseUniqueConstraint { Table = table, Name = name.StartsWith("sqlite_", StringComparison.Ordinal) ? "" : name };
                foreach (var (column, _) in keys)
                {
                    unique.Columns.Add(column!);
                }

                table.UniqueConstraints.Add(unique);
                continue;
            }

            var index = new DatabaseIndex
            {
                Table = table,
                Name = name,
                IsUnique = Number(indexRow, "unique") != 0,
                Filter = (Number(indexRow, "partial") != 0) && indexSql.TryGetValue(name, out var sql) ? IndexFilter(sql) : null
            };
            foreach (var (column, descending) in keys)
            {
                index.Columns.Add(column!);
                index.IsDescending.Add(descending);
            }

            if (index.Columns.Count > 0)
            {
                table.Indexes.Add(index);
            }
        }
    }

    private void ReadForeignKeys(DbConnection connection, DatabaseTable table, Dictionary<string, DatabaseTable> tables, ILogger? logger)
    {
        foreach (var group in Rows(connection, $"PRAGMA foreign_key_list({Quote(table.Name)})").GroupBy(r => Number(r, "id")))
        {
            var first = group.First();
            if (!tables.TryGetValue(Text(first, "table")!, out var principal))
            {
                logger?.LogWarning(Microsoft.EntityFrameworkCore.Diagnostics.SqliteEventId.ForeignKeyReferencesMissingTableWarning,
                    "Foreign key '{ForeignKeyId}' on table '{Table}' references missing table '{PrincipalTable}'.",
                    group.Key, table.Name, Text(first, "table"));
                continue;
            }

            var foreignKey = new DatabaseForeignKey
            {
                Table = table,
                PrincipalTable = principal,
                Name = $"FK_{table.Name}_{group.Key}",
                OnDelete = DeleteAction(Text(first, "on_delete"))
            };
            foreach (var row in group.OrderBy(r => Number(r, "seq")))
            {
                var dependent = table.Columns.FirstOrDefault(c => c.Name == Text(row, "from"));
                var position = (int)Number(row, "seq");
                // REFERENCES "Blogs" with no column list is the principal's key.
                var principalColumn = Text(row, "to") is { } to
                    ? principal.Columns.FirstOrDefault(c => c.Name == to)
                    : (principal.PrimaryKey is { } key) && (position < key.Columns.Count) ? key.Columns[position] : null;
                if ((dependent == null) || (principalColumn == null))
                {
                    if (principalColumn == null)
                    {
                        logger?.LogWarning(Microsoft.EntityFrameworkCore.Diagnostics.SqliteEventId.ForeignKeyPrincipalColumnMissingWarning,
                            "Foreign key '{ForeignKeyId}' on table '{Table}' references missing column '{PrincipalColumn}' on table '{PrincipalTable}'.",
                            group.Key, table.Name, Text(row, "to"), principal.Name);
                    }

                    foreignKey.Columns.Clear();
                    break;
                }

                foreignKey.Columns.Add(dependent);
                foreignKey.PrincipalColumns.Add(principalColumn);
            }

            if (foreignKey.Columns.Count > 0)
            {
                table.ForeignKeys.Add(foreignKey);
            }
        }
    }

    /// <summary>The condition of a partial index's <c>CREATE INDEX ... (columns) WHERE condition</c>, or null.</summary>
    internal static string? IndexFilter(string createIndexSql)
    {
        var plain = WithoutQuotedText(createIndexSql);
        var open = plain.IndexOf('(');
        if (open < 0)
        {
            return null;
        }

        var depth = 0;
        for (var i = open; i < plain.Length; i++)
        {
            if (plain[i] == '(')
            {
                depth++;
                continue;
            }

            if (plain[i] != ')')
            {
                continue;
            }

            depth--;
            if (depth > 0)
            {
                continue;
            }

            var rest = plain[(i + 1)..];
            var where = Regex.Match(rest, @"^\s*WHERE\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return where.Success ? createIndexSql[(i + 1 + where.Length)..].Trim() : null;
        }

        return null;
    }

    // The text with every quoted run ('...', "...", [...], `...`) blanked to spaces, keeping each character's position.
    private static string WithoutQuotedText(string sql)
    {
        var text = new StringBuilder(sql);
        char? close = null;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (close == null)
            {
                close = c switch
                {
                    '\'' => '\'',
                    '"' => '"',
                    '`' => '`',
                    '[' => ']',
                    _ => null
                };
                continue;
            }

            if (c == close)
            {
                close = null;
                continue;
            }

            text[i] = ' ';
        }

        return text.ToString();
    }

    private static string Quote(string name) => '"' + name.Replace("\"", "\"\"", StringComparison.Ordinal) + '"';

    private static long Number(Dictionary<string, object?> row, string column)
        => row.TryGetValue(column, out var value) && (value != null) ? Convert.ToInt64(value, CultureInfo.InvariantCulture) : 0;

    private static List<Dictionary<string, object?>> Rows(DbConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var rows = new List<Dictionary<string, object?>>();
        while (reader.Read())
        {
            var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < reader.FieldCount; i++)
            {
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            }

            rows.Add(row);
        }

        return rows;
    }

    protected override ReferentialAction? DeleteAction(string? action)
        => action?.ToUpperInvariant() switch
        {
            "CASCADE" => ReferentialAction.Cascade,
            "SET NULL" => ReferentialAction.SetNull,
            "SET DEFAULT" => ReferentialAction.SetDefault,
            "RESTRICT" => ReferentialAction.Restrict,
            "NO ACTION" => ReferentialAction.NoAction,
            _ => null
        };
}

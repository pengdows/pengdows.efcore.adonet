using System.Collections;
using System.Data.Common;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Net;
using System.Net.NetworkInformation;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NpgsqlTypes;
using pengdows.efcore.adonet.Storage;

namespace pengdows.efcore.adonet.postgresql;

internal sealed class PostgreSqlProviderTypeMappingPlugin(IServiceProvider services) : IRelationalTypeMappingSourcePlugin
{
    public RelationalTypeMapping? FindMapping(in RelationalTypeMappingInfo mappingInfo)
    {
        if (mappingInfo.ClrType == typeof(IPAddress)
            && (mappingInfo.StoreTypeName == null || IsStoreType(mappingInfo, "inet")))
        {
            return new PostgreSqlProviderTypeMapping(typeof(IPAddress), "inet", JsonIPAddressReaderWriter.Instance);
        }

        if (mappingInfo.ClrType == typeof(PhysicalAddress)
            && (mappingInfo.StoreTypeName == null || IsStoreType(mappingInfo, "macaddr") || IsStoreType(mappingInfo, "macaddr8")))
        {
            return new PostgreSqlNamedTypeMapping(typeof(PhysicalAddress), mappingInfo.StoreTypeName ?? "macaddr", JsonPhysicalAddressReaderWriter.Instance);
        }

        if (mappingInfo.ClrType == typeof(DateOnly)
            && (mappingInfo.StoreTypeName == null || IsStoreType(mappingInfo, "date")))
        {
            return new PostgreSqlDateOnlyMapping(mappingInfo.StoreTypeName ?? "date", services.GetRequiredService<ITypeMappingDialect>());
        }

        if (mappingInfo.ClrType is { IsGenericType: true } range
            && range.GetGenericTypeDefinition() == typeof(NpgsqlRange<>)
            && mappingInfo.StoreTypeNameBase is { } rangeStore
            && rangeStore.EndsWith("range", StringComparison.OrdinalIgnoreCase))
        {
            return new PostgreSqlProviderTypeMapping(range, mappingInfo.StoreTypeName!);
        }

        // A DateTime over a timestamptz column is sent as that type, so a UTC value isn't refused as timestamp.
        if (mappingInfo.ClrType == typeof(DateTime) && IsStoreType(mappingInfo, "timestamp with time zone"))
        {
            return new PostgreSqlTimestampWithTimeZoneMapping(mappingInfo.StoreTypeName!, services.GetRequiredService<ITypeMappingDialect>());
        }

        // PostgreSQL timestamps retain microseconds (10 ticks), while .NET DateTime values may have 100 ns precision.
        // Npgsql rounds on write; applying the same precision in the mapping keeps query results and parameter values aligned.
        if (mappingInfo.ClrType == typeof(DateTime)
            && (mappingInfo.StoreTypeName == null || IsStoreType(mappingInfo, "timestamp without time zone")))
        {
            return new PostgreSqlDateTimeMapping(mappingInfo.StoreTypeName ?? "timestamp", services.GetRequiredService<ITypeMappingDialect>());
        }

        // A text value over a json, jsonb or xml column: PostgreSQL types text by the column only when the parameter names its type.
        if (mappingInfo.ClrType == typeof(string)
            && mappingInfo.StoreTypeNameBase is { } textStore
            && (IsStoreType(mappingInfo, "json") || IsStoreType(mappingInfo, "jsonb") || IsStoreType(mappingInfo, "xml")))
        {
            return new PostgreSqlTextTypedMapping(textStore);
        }

        if (mappingInfo.StoreTypeName is null && mappingInfo.ClrType is { } defaultClr
            && DefaultStoreTypes.TryGetValue(defaultClr, out var defaultStore))
        {
            return new PostgreSqlNamedTypeMapping(defaultClr, defaultStore);
        }

        // A value PostgreSQL won't take as text: the parameter names the column's type. Bound as its CLR type, as pengdows.crud
        // does (MAC addresses bind PhysicalAddress; Npgsql rejects a string for macaddr, and cidr needs a network value).
        if (mappingInfo.StoreTypeNameBase is { } namedStore
            && NamedTypeClr(mappingInfo.ClrType, namedStore) is { } namedClr)
        {
            return new PostgreSqlNamedTypeMapping(namedClr, mappingInfo.StoreTypeName ?? namedStore);
        }

        if (mappingInfo.ClrType is { IsArray: true } arrayType
            && arrayType != typeof(byte[])
            && mappingInfo.StoreTypeName is { } arrayStore
            && arrayStore.EndsWith("[]", StringComparison.Ordinal))
        {
            var elementType = arrayType.GetElementType()!;
            // Range and text-typed elements are built here: asking the source while the model is finalizing fails.
            var element = mappingInfo.ElementTypeMapping as RelationalTypeMapping
                ?? ElementMapping(elementType, arrayStore[..^2])
                ?? services.GetRequiredService<IRelationalTypeMappingSource>().FindMapping(elementType, arrayStore[..^2]);
            return element == null ? null : new PostgreSqlArrayTypeMapping(arrayType, arrayStore, element);
        }

        if (mappingInfo.ClrType is { IsArray: true } inferredArray
            && inferredArray != typeof(byte[])
            && mappingInfo.StoreTypeName is null)
        {
            var elementType = inferredArray.GetElementType()!;
            var element = mappingInfo.ElementTypeMapping as RelationalTypeMapping
                ?? services.GetRequiredService<IRelationalTypeMappingSource>().FindMapping(elementType);
            if (element is not null)
            {
                return new PostgreSqlArrayTypeMapping(inferredArray, element.StoreType + "[]", element);
            }
        }

        return null;
    }

    private static RelationalTypeMapping? ElementMapping(Type elementType, string storeType)
    {
        if (elementType.IsGenericType && elementType.GetGenericTypeDefinition() == typeof(NpgsqlRange<>)
            && storeType.EndsWith("range", StringComparison.OrdinalIgnoreCase))
        {
            return new PostgreSqlProviderTypeMapping(elementType, storeType);
        }

        if (NamedTypeClr(elementType, storeType) is { } namedElement)
        {
            return new PostgreSqlNamedTypeMapping(namedElement, storeType);
        }

        return elementType == typeof(string) && storeType is "json" or "jsonb" or "xml"
            ? new PostgreSqlTextTypedMapping(storeType)
            : null;
    }

    // PostgreSQL types the parameter must name (its DataTypeName) and bind as their CLR value, because the text form is
    // refused or typed differently: the network, geometric, text-search, bit and identifier types, and the multirange types,
    // which are arrays of their range type. Each entry is the CLR type Npgsql reads and writes for the store type.
    private static readonly Dictionary<string, Type> NamedStoreTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["macaddr"] = typeof(PhysicalAddress),
        ["macaddr8"] = typeof(PhysicalAddress),
        ["cidr"] = typeof(IPNetwork),
        ["xid8"] = typeof(ulong),
        ["jsonpath"] = typeof(string),
        ["point"] = typeof(NpgsqlPoint),
        ["lseg"] = typeof(NpgsqlLSeg),
        ["path"] = typeof(NpgsqlPath),
        ["box"] = typeof(NpgsqlBox),
        ["line"] = typeof(NpgsqlLine),
        ["circle"] = typeof(NpgsqlCircle),
        ["polygon"] = typeof(NpgsqlPolygon),
        ["pg_lsn"] = typeof(NpgsqlLogSequenceNumber),
        ["tsvector"] = typeof(NpgsqlTsVector),
        ["tsquery"] = typeof(NpgsqlTsQuery),
        ["money"] = typeof(decimal),
        ["time with time zone"] = typeof(DateTimeOffset),
        ["tid"] = typeof(NpgsqlTid),
        ["oid"] = typeof(uint),
        ["regtype"] = typeof(uint),
        ["regconfig"] = typeof(uint),
        ["cid"] = typeof(uint),
        ["bit"] = typeof(BitArray),
        ["bit varying"] = typeof(BitArray),
        ["int4multirange"] = typeof(NpgsqlRange<int>[]),
        ["int8multirange"] = typeof(NpgsqlRange<long>[]),
        ["nummultirange"] = typeof(NpgsqlRange<decimal>[]),
        ["datemultirange"] = typeof(NpgsqlRange<DateOnly>[]),
        ["tsmultirange"] = typeof(NpgsqlRange<DateTime>[]),
        ["tstzmultirange"] = typeof(NpgsqlRange<DateTime>[]),
    };

    // The one PostgreSQL type a CLR type has, used when the model names no store type (a collection's element, for one).
    // CLR types with more than one PostgreSQL type (uint, decimal, DateTime ranges) are left out: they need a store type.
    // BitArray defaults to the varying form, which holds any length.
    private static readonly Dictionary<Type, string> DefaultStoreTypes = new()
    {
        [typeof(NpgsqlPoint)] = "point",
        [typeof(NpgsqlLSeg)] = "lseg",
        [typeof(NpgsqlPath)] = "path",
        [typeof(NpgsqlBox)] = "box",
        [typeof(NpgsqlLine)] = "line",
        [typeof(NpgsqlCircle)] = "circle",
        [typeof(NpgsqlPolygon)] = "polygon",
        [typeof(NpgsqlTsVector)] = "tsvector",
        [typeof(NpgsqlTsQuery)] = "tsquery",
        [typeof(NpgsqlTid)] = "tid",
        [typeof(NpgsqlLogSequenceNumber)] = "pg_lsn",
        [typeof(IPNetwork)] = "cidr",
        [typeof(PhysicalAddress)] = "macaddr",
        [typeof(BitArray)] = "bit varying",
        [typeof(NpgsqlRange<int>)] = "int4range",
        [typeof(NpgsqlRange<long>)] = "int8range",
        [typeof(NpgsqlRange<decimal>)] = "numrange",
        [typeof(NpgsqlRange<DateOnly>)] = "daterange",
        [typeof(NpgsqlRange<DateTime>)] = "tsrange",
        [typeof(NpgsqlRange<DateTimeOffset>)] = "tstzrange",
    };

    // The CLR type a PostgreSQL type binds as, when the parameter must name the type: null when the pair isn't one of these.
    private static Type? NamedTypeClr(Type? clrType, string storeType)
        => clrType is not null && NamedStoreTypes.TryGetValue(storeType, out var named) && named == clrType ? clrType : null;

    private static bool IsStoreType(in RelationalTypeMappingInfo info, string type)
    {
        if (string.Equals(info.StoreTypeNameBase, type, StringComparison.OrdinalIgnoreCase)
            || string.Equals(info.StoreTypeName, type, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var storeType = info.StoreTypeName?.Trim();
        if (storeType is null || !storeType.Contains('('))
        {
            return false;
        }

        var open = storeType.IndexOf('(');
        var close = storeType.IndexOf(')', open + 1);
        return close > open
            && string.Equals(storeType[..open] + storeType[(close + 1)..], type, StringComparison.OrdinalIgnoreCase);
    }
}

internal sealed class PostgreSqlProviderTypeMapping : RelationalTypeMapping
{
    public PostgreSqlProviderTypeMapping(Type clrType, string storeType, JsonValueReaderWriter? jsonValueReaderWriter = null)
        : this(new RelationalTypeMappingParameters(new CoreTypeMappingParameters(clrType, jsonValueReaderWriter: jsonValueReaderWriter), storeType))
    {
    }

    private PostgreSqlProviderTypeMapping(RelationalTypeMappingParameters parameters)
        : base(parameters)
    {
    }

    protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
        => new PostgreSqlProviderTypeMapping(parameters);

    // A range literal is its text, cast to the range type: '[1,5)'::int4range.
    protected override string GenerateNonNullSqlLiteral(object value)
        => value switch
        {
            IPAddress address => "'" + address + "'::" + StoreType,
            _ when value.GetType() is { IsGenericType: true } range && range.GetGenericTypeDefinition() == typeof(NpgsqlRange<>)
                => RangeLiteral(value),
            _ => throw new NotSupportedException("PostgreSQL provider-specific literals require their native type syntax."),
        };

    private string RangeLiteral(object range)
    {
        var type = range.GetType();
        object? Property(string name) => type.GetProperty(name)!.GetValue(range);
        if ((bool)Property(nameof(NpgsqlRange<int>.IsEmpty))!)
        {
            return "'empty'::" + StoreType;
        }

        var lowerInfinite = (bool)Property(nameof(NpgsqlRange<int>.LowerBoundInfinite))!;
        var upperInfinite = (bool)Property(nameof(NpgsqlRange<int>.UpperBoundInfinite))!;
        var open = lowerInfinite || !(bool)Property(nameof(NpgsqlRange<int>.LowerBoundIsInclusive))! ? "(" : "[";
        var close = upperInfinite || !(bool)Property(nameof(NpgsqlRange<int>.UpperBoundIsInclusive))! ? ")" : "]";
        var lower = lowerInfinite ? "" : RangeBound(Property(nameof(NpgsqlRange<int>.LowerBound)));
        var upper = upperInfinite ? "" : RangeBound(Property(nameof(NpgsqlRange<int>.UpperBound)));
        return "'" + open + lower + "," + upper + close + "'::" + StoreType;
    }

    private static string RangeBound(object? bound)
        => bound switch
        {
            DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateTime time => time.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture),
            _ => Convert.ToString(bound, CultureInfo.InvariantCulture) ?? ""
        };
}

// Npgsql sends a UTC DateTime as timestamp without time zone unless the parameter names timestamptz.
internal sealed class PostgreSqlTimestampWithTimeZoneMapping : AdoNetDateTimeTypeMapping
{
    private readonly ITypeMappingDialect _mappingDialect;

    public PostgreSqlTimestampWithTimeZoneMapping(string storeType, ITypeMappingDialect dialect)
        : base(storeType, dialect)
        => _mappingDialect = dialect;

    private PostgreSqlTimestampWithTimeZoneMapping(RelationalTypeMappingParameters parameters, ITypeMappingDialect dialect)
        : base(parameters, dialect)
        => _mappingDialect = dialect;

    protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
        => new PostgreSqlTimestampWithTimeZoneMapping(parameters, _mappingDialect);

    protected override void ConfigureParameter(DbParameter parameter)
    {
        base.ConfigureParameter(parameter);
        if (parameter.Value is DateTime value)
        {
            parameter.Value = PostgreSqlDateTimePrecision.Normalize(value);
        }

        if (parameter is NpgsqlParameter npgsql)
        {
            npgsql.DataTypeName = StoreType;
        }
    }

    protected override string GenerateNonNullSqlLiteral(object value)
        => value is DateTime dateTime && PostgreSqlDateTimePrecision.IsInfinity(dateTime)
            ? (StoreType.Contains("WITH TIME ZONE", StringComparison.OrdinalIgnoreCase) ? "TIMESTAMPTZ " : "TIMESTAMP ")
                + (dateTime == DateTime.MaxValue ? "'infinity'" : "'-infinity'")
            : _mappingDialect.FormatLiteral(value, StoreType, base.GenerateNonNullSqlLiteral(value));
}

internal sealed class PostgreSqlDateTimeMapping : AdoNetDateTimeTypeMapping
{
    private readonly ITypeMappingDialect _mappingDialect;

    public PostgreSqlDateTimeMapping(string storeType, ITypeMappingDialect dialect)
        : base(storeType, dialect)
        => _mappingDialect = dialect;

    private PostgreSqlDateTimeMapping(RelationalTypeMappingParameters parameters, ITypeMappingDialect dialect)
        : base(parameters, dialect)
        => _mappingDialect = dialect;

    public static new PostgreSqlDateTimeMapping Default { get; } = new("timestamp", AnsiTypeMappings.Instance);

    protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
        => new PostgreSqlDateTimeMapping(parameters, _mappingDialect);

    protected override void ConfigureParameter(DbParameter parameter)
    {
        base.ConfigureParameter(parameter);
        if (parameter.Value is DateTime value)
        {
            parameter.Value = PostgreSqlDateTimePrecision.Normalize(value);
        }
    }

    protected override string GenerateNonNullSqlLiteral(object value)
        => value is DateTime dateTime && PostgreSqlDateTimePrecision.IsInfinity(dateTime)
            ? "TIMESTAMP " + (dateTime == DateTime.MaxValue ? "'infinity'" : "'-infinity'")
            : _mappingDialect.FormatLiteral(value, StoreType, base.GenerateNonNullSqlLiteral(value));
}

internal static class PostgreSqlDateTimePrecision
{
    public static bool IsInfinity(DateTime value)
        => InfinityConversionsEnabled && (value == DateTime.MinValue || value == DateTime.MaxValue);

    public static bool IsInfinity(DateOnly value)
        => InfinityConversionsEnabled && (value == DateOnly.MinValue || value == DateOnly.MaxValue);

    public static DateTime Normalize(DateTime value)
        => value == DateTime.MinValue || value == DateTime.MaxValue
            ? value
            : new DateTime(value.Ticks - value.Ticks % 10, value.Kind);

    private static bool InfinityConversionsEnabled
        => !AppContext.TryGetSwitch("Npgsql.DisableDateTimeInfinityConversions", out var disabled) || !disabled;
}

internal sealed class PostgreSqlDateOnlyMapping : AdoNetDateOnlyTypeMapping
{
    private readonly ITypeMappingDialect _mappingDialect;

    public PostgreSqlDateOnlyMapping(string storeType, ITypeMappingDialect dialect)
        : base(storeType, dialect)
        => _mappingDialect = dialect;

    private PostgreSqlDateOnlyMapping(RelationalTypeMappingParameters parameters, ITypeMappingDialect dialect)
        : base(parameters, dialect)
        => _mappingDialect = dialect;

    protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
        => new PostgreSqlDateOnlyMapping(parameters, _mappingDialect);

    protected override string GenerateNonNullSqlLiteral(object value)
        => value is DateOnly date && PostgreSqlDateTimePrecision.IsInfinity(date)
            ? "DATE " + (date == DateOnly.MaxValue ? "'infinity'" : "'-infinity'")
            : _mappingDialect.FormatLiteral(value, StoreType, base.GenerateNonNullSqlLiteral(value));

    protected override void ConfigureParameter(DbParameter parameter)
    {
        base.ConfigureParameter(parameter);
        if (parameter is NpgsqlParameter npgsql)
        {
            npgsql.DataTypeName = StoreType;
        }
    }
}

// Names its store type on the parameter (Npgsql's DataTypeName) and binds the CLR value as it is: for types whose text form
// PostgreSQL rejects (macaddr, cidr, xid8, jsonpath).
internal sealed class PostgreSqlNamedTypeMapping : RelationalTypeMapping
{
    public PostgreSqlNamedTypeMapping(Type clrType, string storeType, JsonValueReaderWriter? jsonValueReaderWriter = null)
        : this(new RelationalTypeMappingParameters(new CoreTypeMappingParameters(clrType, jsonValueReaderWriter: jsonValueReaderWriter), storeType))
    {
    }

    private PostgreSqlNamedTypeMapping(RelationalTypeMappingParameters parameters)
        : base(parameters)
    {
    }

    protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
        => new PostgreSqlNamedTypeMapping(parameters);

    protected override void ConfigureParameter(DbParameter parameter)
    {
        base.ConfigureParameter(parameter);
        if (parameter is NpgsqlParameter npgsql)
        {
            npgsql.DataTypeName = StoreType;
        }
    }

    // The value's text, quoted and cast to the store type; a bit string is PostgreSQL's B'...' literal.
    protected override string GenerateNonNullSqlLiteral(object value)
        => value is BitArray bits
            ? "B'" + string.Concat(bits.Cast<bool>().Select(bit => bit ? "1" : "0")) + "'"
            : "'" + (Convert.ToString(value, CultureInfo.InvariantCulture) ?? "").Replace("'", "''", StringComparison.Ordinal)
                + "'::" + StoreType;
}

internal sealed class JsonIPAddressReaderWriter : JsonValueReaderWriter<IPAddress>
{
    private static readonly PropertyInfo InstanceProperty = typeof(JsonIPAddressReaderWriter).GetProperty(nameof(Instance))!;
    public static JsonIPAddressReaderWriter Instance { get; } = new();
    private JsonIPAddressReaderWriter() { }
    public override IPAddress FromJsonTyped(ref Utf8JsonReaderManager manager, object? existingObject = null)
        => IPAddress.Parse(manager.CurrentReader.GetString()!);
    public override void ToJsonTyped(Utf8JsonWriter writer, IPAddress value)
        => writer.WriteStringValue(value.ToString());
    public override Expression ConstructorExpression => Expression.Property(null, InstanceProperty);
}

internal sealed class JsonPhysicalAddressReaderWriter : JsonValueReaderWriter<PhysicalAddress>
{
    private static readonly PropertyInfo InstanceProperty = typeof(JsonPhysicalAddressReaderWriter).GetProperty(nameof(Instance))!;
    public static JsonPhysicalAddressReaderWriter Instance { get; } = new();
    private JsonPhysicalAddressReaderWriter() { }
    public override PhysicalAddress FromJsonTyped(ref Utf8JsonReaderManager manager, object? existingObject = null)
        => PhysicalAddress.Parse(manager.CurrentReader.GetString()!);
    public override void ToJsonTyped(Utf8JsonWriter writer, PhysicalAddress value)
        => writer.WriteStringValue(value.ToString());
    public override Expression ConstructorExpression => Expression.Property(null, InstanceProperty);
}

// Names its store type on the parameter (Npgsql's DataTypeName), so PostgreSQL takes the text as that type.
internal sealed class PostgreSqlTextTypedMapping : RelationalTypeMapping
{
    public PostgreSqlTextTypedMapping(string storeType)
        : this(new RelationalTypeMappingParameters(new CoreTypeMappingParameters(typeof(string)), storeType))
    {
    }

    private PostgreSqlTextTypedMapping(RelationalTypeMappingParameters parameters)
        : base(parameters)
    {
    }

    protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
        => new PostgreSqlTextTypedMapping(parameters);

    protected override void ConfigureParameter(DbParameter parameter)
    {
        base.ConfigureParameter(parameter);
        if (parameter is NpgsqlParameter npgsql)
        {
            npgsql.DataTypeName = StoreType;
        }
    }

    protected override string GenerateNonNullSqlLiteral(object value)
        => "'" + ((string)value).Replace("'", "''", StringComparison.Ordinal) + "'::" + StoreType;
}

internal sealed class PostgreSqlArrayTypeMapping : RelationalTypeMapping, IArrayTypeMapping
{
    public PostgreSqlArrayTypeMapping(Type clrType, string storeType, RelationalTypeMapping element)
        : this(CreateArrayParameters(clrType, storeType, element))
    {
    }

    private static RelationalTypeMappingParameters CreateArrayParameters(Type clrType, string storeType, RelationalTypeMapping element)
    {
        ValueConverter? converter = null;
        if (element.Converter is { } elementConverter)
        {
            var elementType = clrType.GetElementType()
                ?? throw new ArgumentException($"Array CLR type '{clrType}' has no element type.", nameof(clrType));
            converter = (ValueConverter)Activator.CreateInstance(
                typeof(PostgreSqlArrayConverter<,>).MakeGenericType(elementType, elementConverter.ProviderClrType),
                elementConverter)!;
        }

        return new RelationalTypeMappingParameters(
            new CoreTypeMappingParameters(clrType, converter, elementMapping: element),
            storeType);
    }

    private PostgreSqlArrayTypeMapping(RelationalTypeMappingParameters parameters)
        : base(parameters)
    {
    }

    public string Elements => "(SELECT ROW_NUMBER() OVER () - 1 AS {1}, unnest({0}) AS {2})";
    public string? Contains => "{1} = ANY({0})";
    public string? Count => "CARDINALITY({0})";
    public string? ElementAt => "({0})[{1} + 1]";

    protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
        => new PostgreSqlArrayTypeMapping(parameters);

    protected override void ConfigureParameter(DbParameter parameter)
    {
        base.ConfigureParameter(parameter);
        if (parameter is NpgsqlParameter npgsql)
        {
            npgsql.DataTypeName = NpgsqlArrayTypeName(StoreType);
        }
    }

    private static string NpgsqlArrayTypeName(string storeType)
    {
        var elementStoreType = storeType;
        while (elementStoreType.EndsWith("[]", StringComparison.Ordinal))
        {
            elementStoreType = elementStoreType[..^2];
        }

        var facets = elementStoreType.IndexOf('(');
        if (facets >= 0)
        {
            elementStoreType = elementStoreType[..facets];
        }

        elementStoreType = elementStoreType.Trim();
        var canonical = elementStoreType.ToLowerInvariant() switch
        {
            "smallint" => "int2",
            "integer" or "int" => "int4",
            "bigint" => "int8",
            "boolean" => "bool",
            "real" => "float4",
            "double precision" => "float8",
            "decimal" => "numeric",
            "character varying" => "varchar",
            "character" => "bpchar",
            "timestamp without time zone" => "timestamp",
            "timestamp with time zone" => "timestamptz",
            "time without time zone" => "time",
            "time with time zone" => "timetz",
            _ => elementStoreType.Contains('"') ? elementStoreType : elementStoreType.ToLowerInvariant()
        };

        return canonical + "[]";
    }

    protected override string GenerateNonNullSqlLiteral(object value)
        => "ARRAY[" + string.Join(", ", ((Array)value).Cast<object>().Select(v => ((RelationalTypeMapping)ElementTypeMapping!).GenerateProviderValueSqlLiteral(v))) + "]";
}

internal sealed class PostgreSqlArrayConverter<TModel, TProvider> : ValueConverter<TModel[], TProvider[]>
{
    public PostgreSqlArrayConverter(ValueConverter elementConverter)
        : base(
            values => values.Select(value => (TProvider)elementConverter.ConvertToProvider(value)!).ToArray(),
            values => values.Select(value => (TModel)elementConverter.ConvertFromProvider(value)!).ToArray())
    {
    }
}

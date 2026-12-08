using System.Data;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace pengdows.efcore.adonet.Storage;

/// <summary>
///     Maps CLR types to EF's stock relational mappings, which bind parameters via the portable
///     <see cref="DbType" /> (never provider-specific parameter types). Store type names come from the dialect.
/// </summary>
internal class AdoNetTypeMappingSource : RelationalTypeMappingSource
{
    private readonly Dictionary<Type, RelationalTypeMapping> _clrTypeMappings = [];
    private readonly Dictionary<string, RelationalTypeMapping> _storeTypeMappings = new(StringComparer.OrdinalIgnoreCase);
    private readonly ITypeMappingDialect _typeMappings;
    private readonly ISqlDialect _sql;

    public AdoNetTypeMappingSource(
        TypeMappingSourceDependencies dependencies,
        RelationalTypeMappingSourceDependencies relationalDependencies,
        ITypeMappingDialect typeMappings,
        ISqlDialect sql)
        : base(dependencies, relationalDependencies)
    {
        _typeMappings = typeMappings;
        _sql = sql;

        foreach (var clrType in AnsiTypeMappings.SupportedClrTypes)
        {
            if (typeMappings.GetStoreType(clrType) is not { } storeType)
            {
                continue;
            }

            var mapping = CreateMapping(clrType, storeType, sql);
            _clrTypeMappings[clrType] = mapping;
        }

        foreach (var (clrType, mapping) in _clrTypeMappings)
        {
            var storeType = mapping.StoreType;
            var baseName = storeType.IndexOf('(') is > 0 and var parenthesis
                ? storeType[..parenthesis].TrimEnd()
                : storeType;
            var defaultType = typeMappings.GetClrTypes(baseName).FirstOrDefault();
            var defaultMapping = defaultType != null && _clrTypeMappings.TryGetValue(defaultType, out var preferred)
                ? preferred
                : mapping;
            _storeTypeMappings.TryAdd(storeType, defaultMapping);
            _storeTypeMappings.TryAdd(baseName, defaultMapping);
        }
    }

    protected virtual RelationalTypeMapping CreateMapping(Type clrType, string storeType, ISqlDialect sql)
    {
        var mapping = clrType switch
        {
            _ when clrType == typeof(bool) => new AdoNetBoolTypeMapping(storeType, sql.TrueLiteral, sql.FalseLiteral),
            _ when clrType == typeof(byte) => new AdoNetByteTypeMapping(storeType, _typeMappings),
            _ when clrType == typeof(char) => new CharTypeMapping(storeType),
            _ when clrType == typeof(sbyte) => new AdoNetSByteTypeMapping(storeType, _typeMappings),
            _ when clrType == typeof(short) => new AdoNetShortTypeMapping(storeType, _typeMappings),
            _ when clrType == typeof(ushort) => new UShortTypeMapping(storeType),
            _ when clrType == typeof(uint) => new UIntTypeMapping(storeType),
            _ when clrType == typeof(int) => new AdoNetIntTypeMapping(storeType, _typeMappings),
            _ when clrType == typeof(long) => new AdoNetLongTypeMapping(storeType, _typeMappings),
            _ when clrType == typeof(ulong) => new AdoNetULongTypeMapping(storeType, _typeMappings),
            _ when clrType == typeof(float) => new AdoNetFloatTypeMapping(storeType, _typeMappings),
            _ when clrType == typeof(double) => new AdoNetDoubleTypeMapping(storeType, _typeMappings),
            _ when clrType == typeof(Half) => AdoNetHalfTypeMapping.Create(storeType),
            _ when clrType == typeof(decimal) => DecimalMapping(storeType),
            _ when clrType == typeof(string) => new AdoNetStringTypeMapping(storeType, sql, _typeMappings),
            // DateTime2 means "no offset" everywhere; some drivers read DbType.DateTime as a time with a zone.
            _ when clrType == typeof(DateTime) => new AdoNetDateTimeTypeMapping(storeType, _typeMappings),
            _ when clrType == typeof(DateTimeOffset) => new AdoNetDateTimeOffsetTypeMapping(storeType, _typeMappings),
            _ when clrType == typeof(DateOnly) => new AdoNetDateOnlyTypeMapping(storeType, _typeMappings),
            _ when clrType == typeof(TimeOnly) => new AdoNetTimeOnlyTypeMapping(storeType, _typeMappings),
            _ when clrType == typeof(TimeSpan) => new AdoNetTimeSpanTypeMapping(storeType, _typeMappings),
            _ when clrType == typeof(Guid) => new AdoNetGuidTypeMapping(storeType, _typeMappings),
            _ when clrType == typeof(byte[]) => new AdoNetByteArrayTypeMapping(storeType, _typeMappings),
            _ => throw new NotSupportedException($"No mapping for CLR type '{clrType}'.")
        };

        // Pass the JSON reader/writer as mapping parameters before wrapping the mapping in provider converters. EF composes
        // enum-to-underlying converters later; doing it in that order preserves the provider's JSON representation.
        return _typeMappings.GetJsonValueReaderWriter(clrType) is { } jsonValueReaderWriter
            ? mapping.Clone(jsonValueReaderWriter: jsonValueReaderWriter)
            : mapping;
    }

    // The dialect's default store type, e.g. DECIMAL(18,2), carries the precision and scale parameters bind with.
    private RelationalTypeMapping DecimalMapping(string storeType)
    {
        var (precision, scale) = DecimalFacets(storeType);
        return new AdoNetDecimalTypeMapping(storeType, _typeMappings, precision, scale);
    }

    // DECIMAL(p,s), DECIMAL(p) meaning scale 0, or plain DECIMAL leaving both to the database.
    private static (int? Precision, int? Scale) DecimalFacets(string storeType)
    {
        var facets = (storeType.IndexOf('(') is > 0 and var open) && storeType.EndsWith(')')
            ? storeType[(open + 1)..^1].Split(',')
            : [];
        int? precision = (facets.Length > 0) && int.TryParse(facets[0], out var p) ? p : null;
        int? scale = (facets.Length > 1) && int.TryParse(facets[1], out var s) ? s : null;
        return (precision, precision == null ? null : (scale ?? 0));
    }

    // EF maps a collection as JSON in a string of the store type, and assumes that string mapping exists (it null-forgives
    // the lookup): a property whose column type holds no string, such as a string over INTEGER, crashed model building
    // with a NullReferenceException instead of EF's own "no mapping" error. EF1001: the method is EF's provider-facing
    // extension point, marked internal like the rest of its provider infrastructure.
#pragma warning disable EF1001
    protected override RelationalTypeMapping? FindCollectionMapping(
        RelationalTypeMappingInfo info,
        Type modelType,
        Type? providerType,
        CoreTypeMapping? elementMapping)
    {
        // A collection the provider maps as its own array type (an array of ranges, say) needs no JSON text mapping.
        if (FindMapping(info.WithConverter(new ValueConverterInfo(modelType, typeof(string), _ => null!))) == null
            && FindMapping(info) == null)
        {
            return null;
        }

        // A JSON primitive collection must use the dialect's element JSON representation when it has one. EF's generic
        // collection converter otherwise creates its element mapping from the core reader/writer source, which loses
        // provider formats such as SQLite's space-separated DateTime strings and hexadecimal byte arrays.
        var jsonProviderElementType = providerType == null
            ? null
            : TryGetCollectionElementType(providerType);
        var jsonElementType = jsonProviderElementType ?? TryGetCollectionElementType(modelType);
        if (jsonElementType is { } jsonElementClr
            && _typeMappings.GetJsonValueReaderWriter(Nullable.GetUnderlyingType(jsonElementClr) ?? jsonElementClr) is { } jsonReaderWriter
            && (elementMapping ?? FindMapping(Nullable.GetUnderlyingType(jsonElementClr) ?? jsonElementClr)) is { } jsonElementMapping)
        {
            elementMapping = jsonElementMapping.WithComposedConverter(
                null,
                elementMapping?.Comparer,
                elementMapping?.KeyComparer,
                elementMapping?.ElementTypeMapping,
                jsonValueReaderWriter: jsonReaderWriter);
        }

        // EF asks without an element mapping when the element has no store type of its own; the collection's store type names it
        // (a collection of ranges, for one, names its range element), so the element is mapped under that store type.
        if (elementMapping is null
            && info.StoreTypeName is { } collectionStore
            && collectionStore.EndsWith("[]", StringComparison.Ordinal)
            && TryGetCollectionElementType(modelType) is { } elementClr)
        {
            elementMapping = FindMapping(elementClr, collectionStore[..^2]) as CoreTypeMapping;
        }

        var mapping = base.FindCollectionMapping(info, modelType, providerType, elementMapping);

        // EF builds primitive collections on top of the string mapping when no explicit store type was supplied.
        // Dialects with native JSON functions must use their JSON store type here; otherwise the dialect emits
        // its array-elements function over VARCHAR, and equivalent dialects lose their JSON operators as well.
        return mapping != null && info.StoreTypeName == null && _sql.Json is { } json
            ? mapping.WithStoreTypeAndSize(json.StoreType, mapping.Size)
            : mapping;
    }
#pragma warning restore EF1001

    // "timestamp(6)" -> "timestamp", as GetClrTypes keys store types.
    private static string StoreTypeBase(string storeType)
        => storeType.IndexOf('(') is var open and >= 0 ? storeType[..open].TrimEnd() : storeType;

    protected override RelationalTypeMapping? FindMapping(in RelationalTypeMappingInfo mappingInfo)
    {
        var requestedClrType = mappingInfo.ClrType;
        // byte[] is both a scalar CLR type and EF's primitive collection of bytes. The element mapping marks the latter;
        // let FindCollectionMapping build its JSON collection mapping instead of allowing the scalar BLOB mapping to win.
        if (requestedClrType == typeof(byte[]) && mappingInfo.ElementTypeMapping != null)
        {
            return null;
        }

        var jsonClrType = requestedClrType;
        var jsonReaderWriter = mappingInfo.JsonValueReaderWriter
            ?? (jsonClrType == null ? null : _typeMappings.GetJsonValueReaderWriter(jsonClrType));
        if (requestedClrType != null
            && jsonReaderWriter != null
            && _clrTypeMappings.TryGetValue(requestedClrType, out var dialectMapping))
        {
            return dialectMapping.WithTypeMappingInfo(mappingInfo).Clone(jsonValueReaderWriter: jsonReaderWriter);
        }

        var effectiveMappingInfo = jsonReaderWriter == null
            ? mappingInfo
            : mappingInfo with { JsonValueReaderWriter = jsonReaderWriter };

        // Precompiled queries reconstruct a parameterized primitive collection with its JSON store type but without the
        // element mapping that was present during normal translation. Recreate the collection mapping before the named-store
        // scalar lookup rejects IEnumerable<T> as incompatible with a text store type.
        if (mappingInfo is { ClrType: { } collectionType, StoreTypeName: { } collectionStoreType }
            && collectionType != typeof(string)
            && collectionType != typeof(byte[])
            && _storeTypeMappings.TryGetValue(mappingInfo.StoreTypeNameBase ?? collectionStoreType, out var collectionStoreMapping)
            && collectionStoreMapping.ClrType == typeof(string)
            && TryGetCollectionElementType(collectionType) is { } collectionElementType
            && FindMapping(collectionElementType) is { } collectionElementMapping)
        {
            return FindCollectionMapping(mappingInfo, collectionType, providerType: null, collectionElementMapping);
        }

        // Plugins registered through IRelationalTypeMappingSourcePlugin win.
        // EF's stock source eagerly supplies VARCHAR/VARBINARY for sized properties. Give the dialect the first say for
        // those facets so providers can choose their actual sized type rather than the unsized default. Named store types
        // still go through the normal provider/base resolution below.
        RelationalTypeMapping? mapping = null;
        if (mappingInfo is { ClrType: { } sizedClr, Size: not null }
            && mappingInfo.StoreTypeName == null
            && _clrTypeMappings.TryGetValue(sizedClr, out var sizedMapping)
            && _typeMappings.GetStoreType(
                sizedClr,
                new StoreTypeFacets(
                    mappingInfo.Size,
                    mappingInfo.Precision,
                    mappingInfo.Scale,
                    mappingInfo.IsFixedLength == true,
                    mappingInfo.IsUnicode != false,
                    mappingInfo.IsKeyOrIndex)) is { } dialectStoreType)
        {
            mapping = sizedMapping
                .WithStoreTypeAndSize(dialectStoreType, mappingInfo.Size)
                .WithTypeMappingInfo(mappingInfo);
        }

        mapping ??= base.FindMapping(effectiveMappingInfo);
        if (mapping != null)
        {
            return jsonReaderWriter == null || mapping.JsonValueReaderWriter == jsonReaderWriter
                ? mapping
                : mapping.Clone(jsonValueReaderWriter: jsonReaderWriter);
        }

        // A row version the model leaves the store type of, and no plugin maps: the dialect's, which the database sets on
        // every insert and update.
        if (mappingInfo is { IsRowVersion: true, StoreTypeName: null, ClrType: { } rowVersionClr }
            && _typeMappings.RowVersionStoreType(rowVersionClr) is { } rowVersionStoreType)
        {
            // A byte[] one the database keeps as a time is that time's mapping, read as eight bytes.
            var rowVersionHeld = _typeMappings.GetClrTypes(StoreTypeBase(rowVersionStoreType));
            if (rowVersionClr == typeof(byte[])
                && !rowVersionHeld.Contains(typeof(byte[]))
                && rowVersionHeld.Contains(typeof(DateTime))
                && _clrTypeMappings.TryGetValue(typeof(DateTime), out var timeMapping))
            {
                return (RelationalTypeMapping)timeMapping
                    .WithStoreTypeAndSize(rowVersionStoreType, null)
                    .WithComposedConverter(RowVersionBytesConverter.Instance, RowVersionBytesConverter.Comparer, RowVersionBytesConverter.Comparer);
            }

            if (_clrTypeMappings.TryGetValue(rowVersionClr, out var rowVersionMapping))
            {
                return rowVersionMapping.WithTypeMappingInfo(mappingInfo).WithStoreTypeAndSize(rowVersionStoreType, null);
            }
        }

        // A JSON column (ToJson), in the dialect's JSON type unless the model names another.
        if (mappingInfo.ClrType == typeof(JsonTypePlaceholder))
        {
            return _sql.Json is { } json ? new AdoNetJsonTypeMapping(mappingInfo.StoreTypeName ?? json.StoreType, _sql) : null;
        }

        // A store type the dialect knows decides the CLR type; asked for one it doesn't hold, return nothing, so EF looks
        // for a value converter to one it does (uint over an "int" column reads an int, not a long).
        if (mappingInfo.StoreTypeName is { } named
            && _typeMappings.GetClrTypes(mappingInfo.StoreTypeNameBase ?? named) is { Count: > 0 } held)
        {
            var target = mappingInfo.ClrType ?? held[0];
            if (!held.Contains(target) || !_clrTypeMappings.TryGetValue(target, out mapping))
            {
                return null;
            }

            return WithStoreTypeFacets(mapping.WithTypeMappingInfo(mappingInfo), mappingInfo);
        }

        if (mappingInfo.ClrType is { } clrType
            && _clrTypeMappings.TryGetValue(clrType, out mapping))
        {
            if (mappingInfo.StoreTypeName is { } storeTypeName)
            {
                return WithStoreTypeFacets(mapping.WithStoreTypeAndSize(storeTypeName, mappingInfo.Size), mappingInfo);
            }

            // A precision without a scale means scale 0, not the default mapping's.
            mapping = mapping.WithTypeMappingInfo(mappingInfo);
            if (mappingInfo is { Precision: { } precision, Scale: null } && clrType == typeof(decimal))
            {
                mapping = mapping.WithPrecisionAndScale(precision, 0);
            }

            var facets = new StoreTypeFacets(
                mappingInfo.Size,
                mappingInfo.Precision,
                mappingInfo.Scale,
                mappingInfo.IsFixedLength == true,
                mappingInfo.IsUnicode != false,
                mappingInfo.IsKeyOrIndex);
            return _typeMappings.GetStoreType(clrType, facets) is { } sized
                ? mapping.WithStoreTypeAndSize(sized, mappingInfo.Size)
                : mapping;
        }

        if (mappingInfo.StoreTypeName is { } storeType
            && (_storeTypeMappings.TryGetValue(storeType, out mapping)
                || (mappingInfo.StoreTypeNameBase is { } storeTypeBase
                    && _storeTypeMappings.TryGetValue(storeTypeBase, out mapping))))
        {
            return WithStoreTypeFacets(mapping.WithStoreTypeAndSize(storeType, mappingInfo.Size), mappingInfo);
        }

        return null;
    }

    public override RelationalTypeMapping? FindMapping(IElementType elementType)
    {
        var mapping = base.FindMapping(elementType) as RelationalTypeMapping;
        var providerType = elementType.GetValueConverter()?.ProviderClrType ?? elementType.ClrType;
        return mapping != null && _typeMappings.GetJsonValueReaderWriter(providerType) is { } jsonReaderWriter
            ? (RelationalTypeMapping)mapping.Clone(jsonValueReaderWriter: jsonReaderWriter)
            : mapping;
    }

    public override RelationalTypeMapping? FindMapping(IProperty property)
    {
        var mapping = base.FindMapping(property);
        var providerType = property.GetValueConverter()?.ProviderClrType ?? property.GetProviderClrType();
        var jsonReaderWriter = _typeMappings.GetJsonValueReaderWriter(typeof(byte[]));
        var entityType = property.DeclaringType as IReadOnlyEntityType;
        if (mapping != null && providerType == typeof(byte[]) && entityType?.GetContainerColumnName() != null && jsonReaderWriter != null)
        {
            return (RelationalTypeMapping)mapping.Clone(jsonValueReaderWriter: jsonReaderWriter);
        }

        return mapping as RelationalTypeMapping;
    }

    public override RelationalTypeMapping? FindMapping(Type type)
    {
        var mapping = base.FindMapping(type);
        return mapping != null && _typeMappings.GetJsonValueReaderWriter(type) is { } jsonReaderWriter
            ? mapping.Clone(jsonValueReaderWriter: jsonReaderWriter)
            : mapping;
    }

    private static Type? TryGetCollectionElementType(Type type)
        => type.IsArray
            ? type.GetElementType()
            : type.GetInterfaces().Append(type)
                .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))?.GetGenericArguments()[0];

    // A named decimal type binds with that type's own precision and scale, never the default mapping's (18, 2).
    private static RelationalTypeMapping WithStoreTypeFacets(RelationalTypeMapping mapping, in RelationalTypeMappingInfo mappingInfo)
    {
        if ((mapping.ClrType != typeof(decimal)) || (mappingInfo.StoreTypeName is not { } storeType))
        {
            return mapping;
        }

        var (precision, scale) = DecimalFacets(storeType);
        return mapping.WithPrecisionAndScale(precision, scale);
    }
}

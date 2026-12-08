using Microsoft.EntityFrameworkCore.Storage.Json;

namespace pengdows.efcore.adonet.sqlite;

internal sealed class SqliteJsonValueReaderWriterSource(JsonValueReaderWriterSourceDependencies dependencies)
    : JsonValueReaderWriterSource(dependencies)
{
    public override JsonValueReaderWriter? FindReaderWriter(Type type)
    {
        if (type == typeof(Guid)) return SqliteJsonGuidReaderWriter.Instance;
        if (type == typeof(byte[])) return SqliteJsonByteArrayReaderWriter.Instance;
        if (type == typeof(DateTimeOffset)) return SqliteJsonDateTimeOffsetReaderWriter.Instance;
        if (type == typeof(TimeOnly)) return SqliteJsonTimeOnlyReaderWriter.Instance;
        if (type == typeof(Half)) return SqliteJsonHalfReaderWriter.Instance;
        if (type == typeof(decimal)) return SqliteJsonDecimalReaderWriter.Instance;
        if (type == typeof(ulong)) return SqliteUInt64JsonValueReaderWriter.Instance;

        if (type == typeof(DateTime))
        {
            return SqliteJsonDateTimeReaderWriter.Instance;
        }

        if (type.IsEnum && Enum.GetUnderlyingType(type) == typeof(ulong))
        {
            return (JsonValueReaderWriter?)typeof(SqliteUInt64EnumJsonValueReaderWriter<> )
                .MakeGenericType(type).GetProperty("Instance")!.GetValue(null);
        }

        return base.FindReaderWriter(type);
    }
}

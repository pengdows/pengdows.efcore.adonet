using System.Reflection;
using System.Text.Json;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace pengdows.efcore.adonet.sqlite;

/// <summary>SQLite's JSON representation for enums backed by ulong follows its signed 64-bit integer storage.</summary>
public sealed class SqliteUInt64EnumJsonValueReaderWriter<TEnum> : JsonValueReaderWriter<TEnum>
    where TEnum : struct, Enum
{
    private static readonly PropertyInfo InstanceProperty = typeof(SqliteUInt64EnumJsonValueReaderWriter<TEnum>)
        .GetProperty(nameof(Instance))!;

    public static SqliteUInt64EnumJsonValueReaderWriter<TEnum> Instance { get; } = new();

    private SqliteUInt64EnumJsonValueReaderWriter()
    {
    }

    public override TEnum FromJsonTyped(ref Utf8JsonReaderManager manager, object? existingObject = null)
    {
        var stored = manager.CurrentReader.GetInt64();
        return (TEnum)Enum.ToObject(typeof(TEnum), unchecked((ulong)stored));
    }

    public override void ToJsonTyped(Utf8JsonWriter writer, TEnum value)
        => writer.WriteNumberValue(unchecked((long)Convert.ToUInt64(value, System.Globalization.CultureInfo.InvariantCulture)));

    public override Expression ConstructorExpression
        => Expression.Property(null, InstanceProperty);
}

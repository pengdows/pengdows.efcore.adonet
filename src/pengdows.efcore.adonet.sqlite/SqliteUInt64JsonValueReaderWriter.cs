using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace pengdows.efcore.adonet.sqlite;

/// <summary>SQLite stores unsigned 64-bit JSON integers through its signed INTEGER representation.</summary>
public sealed class SqliteUInt64JsonValueReaderWriter : JsonValueReaderWriter<ulong>
{
    private static readonly PropertyInfo InstanceProperty = typeof(SqliteUInt64JsonValueReaderWriter).GetProperty(nameof(Instance))!;

    public static SqliteUInt64JsonValueReaderWriter Instance { get; } = new();

    private SqliteUInt64JsonValueReaderWriter()
    {
    }

    public override ulong FromJsonTyped(ref Utf8JsonReaderManager manager, object? existingObject = null)
    {
        return manager.CurrentReader.GetUInt64();
    }

    public override void ToJsonTyped(Utf8JsonWriter writer, ulong value)
        => writer.WriteNumberValue(value);

    public override Expression ConstructorExpression => Expression.Property(null, InstanceProperty);
}

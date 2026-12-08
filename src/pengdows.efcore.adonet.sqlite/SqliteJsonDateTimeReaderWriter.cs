using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace pengdows.efcore.adonet.sqlite;

/// <summary>SQLite's JSON representation of DateTime uses the same space-separated form as its relational text mapping.</summary>
public sealed class SqliteJsonDateTimeReaderWriter : JsonValueReaderWriter<DateTime>
{
    private const string Format = @"{0:yyyy\-MM\-dd HH\:mm\:ss.FFFFFFF}";
    private static readonly PropertyInfo InstanceProperty = typeof(SqliteJsonDateTimeReaderWriter).GetProperty(nameof(Instance))!;

    public static SqliteJsonDateTimeReaderWriter Instance { get; } = new();

    private SqliteJsonDateTimeReaderWriter()
    {
    }

    public override DateTime FromJsonTyped(ref Utf8JsonReaderManager manager, object? existingObject = null)
        => DateTime.Parse(manager.CurrentReader.GetString()!, CultureInfo.InvariantCulture);

    public override void ToJsonTyped(Utf8JsonWriter writer, DateTime value)
        => writer.WriteStringValue(string.Format(CultureInfo.InvariantCulture, Format, value));

    public override Expression ConstructorExpression => Expression.Property(null, InstanceProperty);
}

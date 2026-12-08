using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace pengdows.efcore.adonet.sqlite;

/// <summary>SQLite's exact decimal JSON representation, kept as invariant text with at least one fractional digit.</summary>
public sealed class SqliteJsonDecimalReaderWriter : JsonValueReaderWriter<decimal>
{
    private const string Format = "{0:0.0###########################}";
    private static readonly PropertyInfo InstanceProperty = typeof(SqliteJsonDecimalReaderWriter).GetProperty(nameof(Instance))!;

    public static SqliteJsonDecimalReaderWriter Instance { get; } = new();

    private SqliteJsonDecimalReaderWriter()
    {
    }

    public override decimal FromJsonTyped(ref Utf8JsonReaderManager manager, object? existingObject = null)
        => manager.CurrentReader.TokenType == JsonTokenType.String
            ? decimal.Parse(manager.CurrentReader.GetString()!, CultureInfo.InvariantCulture)
            : manager.CurrentReader.GetDecimal();

    public override void ToJsonTyped(Utf8JsonWriter writer, decimal value)
        => writer.WriteStringValue(string.Format(CultureInfo.InvariantCulture, Format, value));

    public override Expression ConstructorExpression => Expression.Property(null, InstanceProperty);
}

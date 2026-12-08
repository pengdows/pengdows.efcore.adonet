using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using System.Text.Encodings.Web;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace pengdows.efcore.adonet.sqlite;

public sealed class SqliteJsonGuidReaderWriter : JsonValueReaderWriter<Guid>
{
    private static readonly PropertyInfo InstanceProperty = typeof(SqliteJsonGuidReaderWriter).GetProperty(nameof(Instance))!;
    public static SqliteJsonGuidReaderWriter Instance { get; } = new();
    private SqliteJsonGuidReaderWriter() { }
    public override Guid FromJsonTyped(ref Utf8JsonReaderManager manager, object? existingObject = null)
        => Guid.Parse(manager.CurrentReader.GetString()!);
    public override void ToJsonTyped(Utf8JsonWriter writer, Guid value)
        => writer.WriteStringValue(value.ToString("D").ToUpperInvariant());
    public override Expression ConstructorExpression => Expression.Property(null, InstanceProperty);
}

public sealed class SqliteJsonByteArrayReaderWriter : JsonValueReaderWriter<byte[]>
{
    private static readonly PropertyInfo InstanceProperty = typeof(SqliteJsonByteArrayReaderWriter).GetProperty(nameof(Instance))!;
    public static SqliteJsonByteArrayReaderWriter Instance { get; } = new();
    private SqliteJsonByteArrayReaderWriter() { }
    public override byte[] FromJsonTyped(ref Utf8JsonReaderManager manager, object? existingObject = null)
        => Convert.FromHexString(manager.CurrentReader.GetString()!);
    public override void ToJsonTyped(Utf8JsonWriter writer, byte[] value)
        => writer.WriteStringValue(Convert.ToHexString(value));
    public override Expression ConstructorExpression => Expression.Property(null, InstanceProperty);
}

public sealed class SqliteJsonDateTimeOffsetReaderWriter : JsonValueReaderWriter<DateTimeOffset>
{
    private const string Format = @"{0:yyyy\-MM\-dd HH\:mm\:ss.FFFFFFFzzz}";
    private static readonly PropertyInfo InstanceProperty = typeof(SqliteJsonDateTimeOffsetReaderWriter).GetProperty(nameof(Instance))!;
    public static SqliteJsonDateTimeOffsetReaderWriter Instance { get; } = new();
    private SqliteJsonDateTimeOffsetReaderWriter() { }
    public override DateTimeOffset FromJsonTyped(ref Utf8JsonReaderManager manager, object? existingObject = null)
        => DateTimeOffset.Parse(manager.CurrentReader.GetString()!, CultureInfo.InvariantCulture);
    public override void ToJsonTyped(Utf8JsonWriter writer, DateTimeOffset value)
    {
        var text = string.Format(CultureInfo.InvariantCulture, Format, value);
        writer.WriteStringValue(JsonEncodedText.Encode(text, JavaScriptEncoder.UnsafeRelaxedJsonEscaping));
    }
    public override Expression ConstructorExpression => Expression.Property(null, InstanceProperty);
}

public sealed class SqliteJsonTimeOnlyReaderWriter : JsonValueReaderWriter<TimeOnly>
{
    private static readonly PropertyInfo InstanceProperty = typeof(SqliteJsonTimeOnlyReaderWriter).GetProperty(nameof(Instance))!;
    public static SqliteJsonTimeOnlyReaderWriter Instance { get; } = new();
    private SqliteJsonTimeOnlyReaderWriter() { }
    public override TimeOnly FromJsonTyped(ref Utf8JsonReaderManager manager, object? existingObject = null)
        => TimeOnly.Parse(manager.CurrentReader.GetString()!, CultureInfo.InvariantCulture);
    // EF's JSON form is always seven fractional digits, whole seconds included ("00:00:00.0000000").
    public override void ToJsonTyped(Utf8JsonWriter writer, TimeOnly value)
        => writer.WriteStringValue(value.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture));
    public override Expression ConstructorExpression => Expression.Property(null, InstanceProperty);
}

public sealed class SqliteJsonHalfReaderWriter : JsonValueReaderWriter<Half>
{
    private static readonly PropertyInfo InstanceProperty = typeof(SqliteJsonHalfReaderWriter).GetProperty(nameof(Instance))!;
    public static SqliteJsonHalfReaderWriter Instance { get; } = new();
    private SqliteJsonHalfReaderWriter() { }
    public override Half FromJsonTyped(ref Utf8JsonReaderManager manager, object? existingObject = null)
        => (Half)manager.CurrentReader.GetSingle();
    public override void ToJsonTyped(Utf8JsonWriter writer, Half value)
        => writer.WriteNumberValue((float)value);
    public override Expression ConstructorExpression => Expression.Property(null, InstanceProperty);
}

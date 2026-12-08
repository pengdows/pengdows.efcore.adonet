namespace pengdows.efcore.adonet.mysql;

/// <summary>Default MySQL store types used when a model doesn't select a store type.</summary>
public sealed class MySqlDefaultDataTypeMappings
{
    public MySqlBooleanType ClrBoolean { get; private set; }
    public MySqlDateTimeType ClrDateTime { get; private set; }
    public MySqlDateTimeType ClrDateTimeOffset { get; private set; }
    public MySqlTimeSpanType ClrTimeSpan { get; private set; }
    public int? ClrTimeOnlyPrecision { get; private set; }

    public MySqlDefaultDataTypeMappings WithClrBoolean(MySqlBooleanType type) { ClrBoolean = type; return this; }
    public MySqlDefaultDataTypeMappings WithClrDateTime(MySqlDateTimeType type) { ClrDateTime = type; return this; }
    public MySqlDefaultDataTypeMappings WithClrDateTimeOffset(MySqlDateTimeType type) { ClrDateTimeOffset = type; return this; }
    public MySqlDefaultDataTypeMappings WithClrTimeSpan(MySqlTimeSpanType type) { ClrTimeSpan = type; return this; }

    /// <summary>Sets the default TIME precision for TimeOnly. Null selects the engine's maximum precision (6).</summary>
    public MySqlDefaultDataTypeMappings WithClrTimeOnly(int? precision)
    {
        if (precision is < 0 or > 6)
        {
            throw new ArgumentOutOfRangeException(nameof(precision), precision, "MySQL TIME precision must be from 0 to 6.");
        }

        ClrTimeOnlyPrecision = precision;
        return this;
    }

    internal MySqlDefaultDataTypeMappings Copy()
        => new MySqlDefaultDataTypeMappings()
            .WithClrBoolean(ClrBoolean)
            .WithClrDateTime(ClrDateTime)
            .WithClrDateTimeOffset(ClrDateTimeOffset)
            .WithClrTimeSpan(ClrTimeSpan)
            .WithClrTimeOnly(ClrTimeOnlyPrecision);
}

public enum MySqlBooleanType { Default, TinyInt1, Bit1, None }
public enum MySqlDateTimeType { Default, DateTime, DateTime6, Timestamp6, Timestamp }
public enum MySqlTimeSpanType { Default, Time, Time6 }

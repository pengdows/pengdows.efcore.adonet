namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

/// <summary>These operations are explicitly unsupported by the Microsoft SQLite translator.</summary>
public partial class TimeSpanTranslationsSqliteTest
{
    public override Task Hours() => AssertTranslationFailed(base.Hours);
    public override Task Minutes() => AssertTranslationFailed(base.Minutes);
    public override Task Seconds() => AssertTranslationFailed(base.Seconds);
    public override Task Milliseconds() => AssertTranslationFailed(base.Milliseconds);
    public override Task Microseconds() => AssertTranslationFailed(base.Microseconds);
    public override Task Nanoseconds() => AssertTranslationFailed(base.Nanoseconds);
}

public partial class TimeOnlyTranslationsSqliteTest
{
    public override Task Microsecond() => AssertTranslationFailed(base.Microsecond);
    public override Task Nanosecond() => AssertTranslationFailed(base.Nanosecond);
    public override Task AddHours() => AssertTranslationFailed(base.AddHours);
    public override Task AddMinutes() => AssertTranslationFailed(base.AddMinutes);
    public override Task Add_TimeSpan() => AssertTranslationFailed(base.Add_TimeSpan);
    public override Task IsBetween() => AssertTranslationFailed(base.IsBetween);
    public override Task Subtract() => AssertTranslationFailed(base.Subtract);
    public override Task FromDateTime_compared_to_property() => AssertTranslationFailed(base.FromDateTime_compared_to_property);
    public override Task FromDateTime_compared_to_parameter() => AssertTranslationFailed(base.FromDateTime_compared_to_parameter);
    public override Task FromDateTime_compared_to_constant() => AssertTranslationFailed(base.FromDateTime_compared_to_constant);
    public override Task FromTimeSpan_compared_to_property() => AssertTranslationFailed(base.FromTimeSpan_compared_to_property);
    public override Task FromTimeSpan_compared_to_parameter() => AssertTranslationFailed(base.FromTimeSpan_compared_to_parameter);
    public override Task Order_by_FromTimeSpan() => AssertTranslationFailed(base.Order_by_FromTimeSpan);
}

public partial class DateOnlyTranslationsSqliteTest
{
    public override Task ToDateTime_property_with_constant_TimeOnly() => AssertTranslationFailed(base.ToDateTime_property_with_constant_TimeOnly);
    public override Task ToDateTime_property_with_property_TimeOnly() => AssertTranslationFailed(base.ToDateTime_property_with_property_TimeOnly);
    public override Task ToDateTime_constant_DateTime_with_property_TimeOnly() => AssertTranslationFailed(base.ToDateTime_constant_DateTime_with_property_TimeOnly);
    public override Task ToDateTime_with_complex_DateTime() => AssertTranslationFailed(base.ToDateTime_with_complex_DateTime);
    public override Task ToDateTime_with_complex_TimeOnly() => AssertTranslationFailed(base.ToDateTime_with_complex_TimeOnly);
}

public partial class DateTimeOffsetTranslationsSqliteTest
{
    public override Task Now() => AssertTranslationFailed(base.Now);
    public override Task UtcNow() => AssertTranslationFailed(base.UtcNow);
    public override Task Date() => AssertTranslationFailed(base.Date);
    public override Task Year() => AssertTranslationFailed(base.Year);
    public override Task Month() => AssertTranslationFailed(base.Month);
    public override Task DayOfYear() => AssertTranslationFailed(base.DayOfYear);
    public override Task Day() => AssertTranslationFailed(base.Day);
    public override Task Hour() => AssertTranslationFailed(base.Hour);
    public override Task Minute() => AssertTranslationFailed(base.Minute);
    public override Task Second() => AssertTranslationFailed(base.Second);
    public override Task Millisecond() => AssertTranslationFailed(base.Millisecond);
    public override Task Microsecond() => AssertTranslationFailed(base.Microsecond);
    public override Task Nanosecond() => AssertTranslationFailed(base.Nanosecond);
    public override Task ToUnixTimeMilliseconds() => AssertTranslationFailed(base.ToUnixTimeMilliseconds);
    public override Task ToUnixTimeSecond() => AssertTranslationFailed(base.ToUnixTimeSecond);
}

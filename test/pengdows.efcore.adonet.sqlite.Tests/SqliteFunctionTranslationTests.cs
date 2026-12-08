using Microsoft.EntityFrameworkCore;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.sqlite.Tests;

/// <summary>
///     The SQL Microsoft's SQLite provider translates that relational EF Core doesn't: its <c>EF.Functions</c>, char and
///     string members, dates stored as text, binary values and decimals. SQL shape only, checked without a database.
///     Behaviour reference (not copied):
///     https://github.com/dotnet/efcore/tree/v10.0.11/src/EFCore.Sqlite.Core/Query/Internal/Translators
/// </summary>
public class SqliteFunctionTranslationTests
{
    private sealed class NullableTextRow
    {
        public int Id { get; set; }
        public string? Text { get; set; }
    }

    private sealed class NullableTextContext(DbContextOptions<NullableTextContext> options) : DbContext(options)
    {
        public DbSet<NullableTextRow> Rows => Set<NullableTextRow>();
    }

    private static SampleContext Context()
        => new(new DbContextOptionsBuilder<SampleContext>().UseAdoNetSqlite("Data Source=:memory:").Options);

    private static string Sql<T>(Func<IQueryable<Sample>, IQueryable<T>> query)
    {
        using var context = Context();
        return query(context.Samples).ToQueryString().ReplaceLineEndings("\n");
    }

    [Fact]
    public void Glob_matches_case_sensitively_with_unix_wildcards()
    {
        var sql = Sql(s => s.Where(x => EF.Functions.Glob(x.Text, "[a-z]*?\"'%_")));

        Assert.Contains("\"s\".\"Text\" GLOB '[a-z]*?\"''%_'", sql);
    }

    [Fact]
    public void Glob_negated_is_not_glob()
    {
        var sql = Sql(s => s.Where(x => !EF.Functions.Glob(x.Text, "a*")));

        Assert.Contains("NOT ((\"s\".\"Text\" GLOB 'a*'))", sql);
    }

    [Fact]
    public void Hex_and_unhex_convert_between_blobs_and_hexadecimal_text()
    {
        Assert.Contains("HEX(\"s\".\"Data\")", Sql(s => s.Select(x => EF.Functions.Hex(x.Data))));
        Assert.Contains("UNHEX(\"s\".\"Text\")", Sql(s => s.Select(x => EF.Functions.Unhex(x.Text))));
        Assert.Contains("UNHEX(\"s\".\"Text\", ' -')", Sql(s => s.Select(x => EF.Functions.Unhex(x.Text, " -"))));
        using var nullableContext = new NullableTextContext(
            new DbContextOptionsBuilder<NullableTextContext>().UseAdoNetSqlite("Data Source=:memory:").Options);
        Assert.Contains("UNHEX", nullableContext.Rows.Select(row => row.Text)
            .Where(text => EF.Functions.Unhex(text!) == null).ToQueryString());
    }

    [Fact]
    public void Substr_of_a_blob_takes_one_based_positions_as_given()
    {
        Assert.Contains("SUBSTR(\"s\".\"Data\", 2)", Sql(s => s.Select(x => EF.Functions.Substr(x.Data, 2))));
        Assert.Contains("SUBSTR(\"s\".\"Data\", 2, 3)", Sql(s => s.Select(x => EF.Functions.Substr(x.Data, 2, 3))));
    }

    [Fact]
    public void Functions_called_outside_a_query_throw()
    {
        Assert.Throws<InvalidOperationException>(() => EF.Functions.Glob("a", "a"));
        Assert.Throws<InvalidOperationException>(() => EF.Functions.Hex([1]));
        Assert.Throws<InvalidOperationException>(() => EF.Functions.Unhex("01"));
        Assert.Throws<InvalidOperationException>(() => EF.Functions.Unhex("01", "-"));
        Assert.Throws<InvalidOperationException>(() => EF.Functions.Substr([1], 1));
        Assert.Throws<InvalidOperationException>(() => EF.Functions.Substr([1], 1, 1));
    }

    [Fact]
    public void Random_is_a_double_from_zero_to_one()
        => Assert.Contains("ABS(RANDOM() / 9223372036854780000.0)", Sql(s => s.Select(x => EF.Functions.Random())));

    [Fact]
    public void First_and_last_character_of_a_string_and_their_case()
    {
        Assert.Contains("UPPER(SUBSTR(\"s\".\"Text\", 1, 1))", Sql(s => s.Select(x => char.ToUpper(x.Text.FirstOrDefault()))));
        Assert.Contains(
            "LOWER(SUBSTR(\"s\".\"Text\", LENGTH(\"s\".\"Text\"), 1))",
            Sql(s => s.Select(x => char.ToLower(x.Text.LastOrDefault()))));
    }

    [Fact]
    public void IndexOf_from_a_position_is_minus_one_when_absent()
        => Assert.Contains(
            "CASE WHEN INSTR(SUBSTR(\"s\".\"Text\", 3), 'x') > 0 THEN INSTR(SUBSTR(\"s\".\"Text\", 3), 'x') + 3 - 1 ELSE 0 END - 1",
            Sql(s => s.Select(x => x.Text.IndexOf("x", 2))));

    [Fact]
    public void Ticks_counts_from_the_julian_day_of_year_one()
        => Assert.Contains(
            "CAST((JULIANDAY(\"s\".\"At\") - 1721425.5) * 864000000000.0 AS INTEGER)",
            Sql(s => s.Select(x => x.At.Ticks)));

    [Fact]
    public void Adding_hours_minutes_and_seconds_keeps_the_text_the_driver_writes()
    {
        var sql = Sql(s => s.Select(x => x.At.AddHours(1.5)));

        Assert.Contains("RTRIM(RTRIM(STRFTIME('%Y-%m-%d %H:%M:%f', \"s\".\"At\", CAST((1.5 * 3600000000.0) / 1000000.0 AS TEXT) || ' seconds'), '0'), '.')", sql);
    }

    [Fact]
    public void Adding_ticks_adds_seconds()
        => Assert.Contains(
            "RTRIM(RTRIM(STRFTIME('%Y-%m-%d %H:%M:%f', \"s\".\"At\", CAST(\"s\".\"Long\" / 10000000.0 AS TEXT) || ' seconds'), '0'), '.')",
            Sql(s => s.Select(x => x.At.AddTicks(x.Long))));

    [Fact]
    public void Adding_to_a_date_stays_a_date()
    {
        Assert.Contains("DATE(\"s\".\"Day\", CAST(3 AS TEXT) || ' days')", Sql(s => s.Select(x => x.Day.AddDays(3))));
        Assert.Contains("DATE(\"s\".\"Day\", CAST(2 AS TEXT) || ' months')", Sql(s => s.Select(x => x.Day.AddMonths(2))));
        Assert.Contains("DATE(\"s\".\"Day\", CAST(1 AS TEXT) || ' years')", Sql(s => s.Select(x => x.Day.AddYears(1))));
    }

    [Fact]
    public void Date_only_year_and_month_operations_compose_in_filter_predicates()
    {
        var sql = Sql(s => s.Where(x => x.Day.AddYears(1).AddMonths(2) > new DateOnly(2025, 1, 1)));

        Assert.Contains("DATE(DATE(\"s\".\"Day\", CAST(1 AS TEXT) || ' years'), CAST(2 AS TEXT) || ' months')", sql);
    }

    [Fact]
    public void Date_only_year_extraction_uses_the_shifted_date()
    {
        var sql = Sql(s => s.Where(x => x.Day.AddYears(1).Year == 2025));

        Assert.Contains("CAST(STRFTIME('%Y', DATE(\"s\".\"Day\", CAST(1 AS TEXT) || ' years')) AS INTEGER)", sql);
    }

    [Fact]
    public void Date_time_components_compose_after_adding_years()
    {
        var milliseconds = Sql(s => s.Select(x => x.At.AddYears(1).Millisecond));
        var timeOfDay = Sql(s => s.Select(x => x.At.AddYears(1).TimeOfDay));
        var year = Sql(s => s.Select(x => x.At.AddYears(1).Year));

        Assert.Contains("STRFTIME('%f',", milliseconds);
        Assert.Contains("STRFTIME('%H:%M:%f',", timeOfDay);
        Assert.Contains("STRFTIME('%Y',", year);
    }

    [Fact]
    public void Character_and_integer_conversions_use_sqlite_character_functions()
    {
        var toInteger = Sql(s => s.Select(x => (int)(char)x.Long));
        var toCharacter = Sql(s => s.Select(x => (char)x.Long));

        Assert.Contains("CAST(CAST(\"s\".\"Long\" AS TEXT) AS INTEGER)", toInteger);
        Assert.Contains("CAST(\"s\".\"Long\" AS TEXT)", toCharacter);
    }

    [Fact]
    public void A_date_from_a_date_and_time_is_the_date_function()
        => Assert.Contains("DATE(\"s\".\"At\")", Sql(s => s.Select(x => DateOnly.FromDateTime(x.At))));

    [Fact]
    public void Time_of_day_is_the_time_without_trailing_zeros()
        => Assert.Contains(
            "RTRIM(RTRIM(STRFTIME('%H:%M:%f', \"s\".\"At\"), '0'), '.')",
            Sql(s => s.Select(x => x.At.TimeOfDay)));

    [Fact]
    public void Byte_array_length_first_byte_and_contains()
    {
        Assert.Contains("LENGTH(\"s\".\"Data\")", Sql(s => s.Select(x => x.Data.Length)));
        Assert.Contains("INSTR(\"s\".\"Data\", UNHEX(PRINTF('%02X', 7))) > 0", Sql(s => s.Where(x => x.Data.Contains((byte)7))));
        Assert.Contains("HEX(SUBSTR(\"s\".\"Data\", 1, 1))", Sql(s => s.Select(x => x.Data.First())));
    }

    [Fact]
    public void Regex_is_match_is_the_regexp_operator()
        => Assert.Contains("(\"s\".\"Text\" REGEXP '^a.*\\d$')", Sql(s => s.Where(x => System.Text.RegularExpressions.Regex.IsMatch(x.Text, "^a.*\\d$"))));

    [Fact]
    public void A_bool_as_text_is_true_or_false()
        => Assert.Contains(
            "CASE \"s\".\"Flag\" WHEN 0 THEN 'False' WHEN 1 THEN 'True' ELSE '' END",
            Sql(s => s.Select(x => x.Flag.ToString())));

    [Fact]
    public void A_date_or_double_as_text_is_never_null()
    {
        Assert.Contains("COALESCE(CAST(\"s\".\"At\" AS TEXT), '')", Sql(s => s.Select(x => x.At.ToString())));
        Assert.Contains("COALESCE(CAST(\"s\".\"Double\" AS TEXT), '')", Sql(s => s.Select(x => x.Double.ToString())));
    }

    // Decimal values are stored as TEXT to preserve precision. Comparisons and ordering therefore need a numeric helper and
    // collation registered on each connection; SQLite's ordinary text comparison gives the wrong result for values like 2 and 10.
    [Fact]
    public void Decimal_comparison_and_ordering_use_exact_decimal_semantics()
    {
        var sql = Sql(s => s.Where(x => x.Decimal > 1.5m).OrderBy(x => x.Decimal).Select(x => x.Decimal + x.Decimal * 2m));

        Assert.Contains("ef_compare(\"s\".\"Decimal\", 1.5) > 0", sql);
        Assert.Contains("ORDER BY \"s\".\"Decimal\" COLLATE \"EF_DECIMAL\"", sql);
    }

    [Fact]
    public void Decimal_arithmetic_uses_exact_value_functions()
    {
        Assert.Contains("ef_add(\"s\".\"Decimal\", 1.0)", Sql(s => s.Select(x => x.Decimal + 1m)));
        Assert.Contains("ef_add(\"s\".\"Decimal\", ef_negate(1.0))", Sql(s => s.Select(x => x.Decimal - 1m)));
        Assert.Contains("ef_multiply(\"s\".\"Decimal\", 2.0)", Sql(s => s.Select(x => x.Decimal * 2m)));
        Assert.Contains("ef_divide(\"s\".\"Decimal\", 2.0)", Sql(s => s.Select(x => x.Decimal / 2m)));
        Assert.Contains("ef_negate(\"s\".\"Decimal\")", Sql(s => s.Select(x => -x.Decimal)));
    }

    [Fact]
    public void Decimal_aggregates_use_exact_value_functions()
    {
        var sql = Sql(s => s.GroupBy(x => x.Flag).Select(group => new
        {
            Sum = group.Sum(x => x.Decimal),
            Average = group.Average(x => x.Decimal),
            Minimum = group.Min(x => x.Decimal),
            Maximum = group.Max(x => x.Decimal),
            DistinctSum = group.Select(x => x.Decimal).Distinct().Sum()
        }));

        Assert.Contains("ef_sum(\"s\".\"Decimal\")", sql);
        Assert.Contains("ef_avg(\"s\".\"Decimal\")", sql);
        Assert.Contains("ef_min(\"s\".\"Decimal\")", sql);
        Assert.Contains("ef_max(\"s\".\"Decimal\")", sql);
        Assert.Contains("DISTINCT", sql);
    }

    [Fact]
    public void Fractional_remainder_is_mod()
    {
        Assert.Contains("ef_mod(\"s\".\"Decimal\", 2.5)", Sql(s => s.Select(x => x.Decimal % 2.5m)));
        Assert.Contains("MOD(\"s\".\"Double\", 2.5)", Sql(s => s.Select(x => x.Double % 2.5)));
        Assert.Contains("\"s\".\"Long\" % 3", Sql(s => s.Select(x => x.Long % 3)));
    }
}

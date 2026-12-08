using Microsoft.EntityFrameworkCore;

namespace pengdows.efcore.adonet.mysql.Tests;

public sealed class MySqlStringComparisonTests
{
    private sealed class StringContext(DbContextOptions<StringContext> options) : DbContext(options)
    {
        public DbSet<Row> Rows => Set<Row>();
    }

    private sealed class Row
    {
        public int Id { get; set; }
        public string Value { get; set; } = "";
    }

    private static StringContext CreateContext(bool enabled, bool mariaDb = false)
        => new(new DbContextOptionsBuilder<StringContext>()
            .AllowManyDialects()
            .UseAdoNetMySqlWithoutDetection("Server=localhost", options => options
                .UseDialect(mariaDb ? MySqlDialect.MariaDb : MySqlDialect.Instance)
                .EnableStringComparisonTranslations(enabled))
            .Options);

    [Fact]
    public void String_comparison_translation_is_opt_in()
    {
        using var context = CreateContext(enabled: false);

        var error = Assert.Throws<InvalidOperationException>(() => context.Rows.Where(row => row.Value.Equals("x", StringComparison.Ordinal)).ToQueryString());
        Assert.Contains("EnableStringComparisonTranslations", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(StringComparison.Ordinal, "BINARY(")]
    [InlineData(StringComparison.CurrentCulture, "BINARY(")]
    [InlineData(StringComparison.InvariantCulture, "BINARY(")]
    [InlineData(StringComparison.OrdinalIgnoreCase, "LOWER(")]
    [InlineData(StringComparison.CurrentCultureIgnoreCase, "LOWER(")]
    [InlineData(StringComparison.InvariantCultureIgnoreCase, "LOWER(")]
    public void Equality_uses_binary_or_case_folded_comparison(StringComparison comparison, string expected)
    {
        using var context = CreateContext(enabled: true);

        var sql = context.Rows.Where(row => row.Value.Equals("needle", comparison)).ToQueryString();

        Assert.Contains(expected, sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Static_equals_with_a_comparison_mode_translates()
    {
        using var context = CreateContext(enabled: true);
        var comparison = StringComparison.OrdinalIgnoreCase;

        var sql = context.Rows.Where(row => string.Equals(row.Value, "needle", comparison)).ToQueryString();

        Assert.Contains("CASE", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("LOWER(", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("@comparison", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Constant_comparison_mode_uses_its_translation_without_a_case_switch()
    {
        using var context = CreateContext(enabled: true);

        var sql = context.Rows.Where(row => row.Value.Equals("needle", StringComparison.Ordinal)).ToQueryString();

        Assert.Contains("BINARY(", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CASE", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Both_mysql_engine_dialects_translate_string_comparisons(bool mariaDb)
    {
        using var context = CreateContext(enabled: true, mariaDb: mariaDb);

        var sql = context.Rows.Where(row => row.Value.Contains("prefix", StringComparison.Ordinal)).ToQueryString();

        Assert.Contains("BINARY(", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("POSITION(", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(StringComparison.Ordinal, "BINARY(")]
    [InlineData(StringComparison.OrdinalIgnoreCase, "LOWER(")]
    public void Starts_ends_contains_and_index_of_use_the_requested_comparison(StringComparison comparison, string expected)
    {
        using var context = CreateContext(enabled: true);

        var starts = context.Rows.Where(row => row.Value.StartsWith("a", comparison)).ToQueryString();
        var ends = context.Rows.Where(row => row.Value.EndsWith("z", comparison)).ToQueryString();
        var contains = context.Rows.Where(row => row.Value.Contains("b", comparison)).ToQueryString();
        var index = context.Rows.Select(row => row.Value.IndexOf("c", comparison)).ToQueryString();
        var indexFrom = context.Rows.Select(row => row.Value.IndexOf("c", 2, comparison)).ToQueryString();

        Assert.Contains(expected, starts, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(expected, ends, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(expected, contains, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(expected, index, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(expected, indexFrom, StringComparison.OrdinalIgnoreCase);
    }
}

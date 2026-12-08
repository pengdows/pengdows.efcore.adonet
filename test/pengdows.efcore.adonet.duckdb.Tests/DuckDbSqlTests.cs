using Microsoft.EntityFrameworkCore;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.duckdb.Tests;

public class DuckDbSqlTests
{
    private static BlogContext Context(Action<DbContextOptionsBuilder> configure)
    {
        var builder = new DbContextOptionsBuilder<BlogContext>();
        configure(builder);
        return new BlogContext(builder.Options);
    }

    private static string PagedQuery(BlogContext context)
    {
        var name = "x";
        return context.Blogs.Where(b => b.Name == name).OrderBy(b => b.Id).Skip(5).Take(10).ToQueryString();
    }

    [Fact]
    public void Uses_dollar_parameters_and_limit_offset()
    {
        using var context = Context(b => b.UseAdoNetDuckDb("Data Source=:memory:"));

        var sql = PagedQuery(context);

        Assert.Contains("= $name", sql);
        Assert.Matches(@"LIMIT \$p\w*\s+OFFSET \$p\w*", sql);
    }

    [Fact]
    public void Regex_is_match_uses_duckdb_regexp_matches()
    {
        using var context = Context(b => b.UseAdoNetDuckDb("Data Source=:memory:"));

        var sql = context.Blogs.Where(blog => System.Text.RegularExpressions.Regex.IsMatch(blog.Name, "^prefix")).ToQueryString();

        Assert.Contains("regexp_matches(", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Guid_version_seven_uses_duckdb_uuidv7()
    {
        using var context = Context(b => b.UseAdoNetDuckDb("Data Source=:memory:"));

        var sql = context.Blogs.Where(_ => Guid.CreateVersion7() != Guid.Empty).Select(blog => blog.Id).ToQueryString();

        Assert.Contains("uuidv7()", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void New_guid_uses_duckdb_uuidv4()
    {
        using var context = Context(b => b.UseAdoNetDuckDb("Data Source=:memory:"));

        var sql = context.Blogs.Where(_ => Guid.NewGuid() != Guid.Empty).Select(blog => blog.Id).ToQueryString();

        Assert.Contains("uuidv4()", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Parquet_query_root_composes_over_duckdb_read_parquet()
    {
        var path = "/tmp/duck db's.parquet";
        using var context = new ParquetContext(new DbContextOptionsBuilder<ParquetContext>()
            .UseAdoNetDuckDb("Data Source=:memory:")
            .Options, path);

        var sql = context.Rows.Where(row => row.Id > 0).ToQueryString();

        Assert.True(sql.Contains("read_parquet", StringComparison.OrdinalIgnoreCase), sql);
        Assert.Contains("\"Id\" > 0", sql);
    }

    [Fact]
    public async Task Parquet_query_root_reads_a_real_duckdb_parquet_file()
    {
        const string path = "/tmp/duck db's.parquet";
        await using var context = new ParquetContext(new DbContextOptionsBuilder<ParquetContext>()
            .UseAdoNetDuckDb("Data Source=:memory:")
            .Options, path);
        try
        {
            await context.Database.ExecuteSqlRawAsync(
                "COPY (SELECT 73 AS \"Id\", 'from parquet' AS \"Name\") TO '/tmp/duck db''s.parquet' (FORMAT PARQUET)",
                TestContext.Current.CancellationToken);

            var row = await context.Rows.SingleAsync(TestContext.Current.CancellationToken);

            Assert.Equal((73, "from parquet"), (row.Id, row.Name));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Csv_query_root_uses_duckdb_read_csv()
    {
        const string path = "/tmp/adonet-source.csv";
        using var context = new CsvContext(new DbContextOptionsBuilder<CsvContext>()
            .UseAdoNetDuckDb("Data Source=:memory:")
            .Options, path);

        var sql = context.Rows.Where(row => row.Id == 7).ToQueryString();

        Assert.Contains("read_csv('/tmp/adonet-source.csv')", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"Id\" = 7", sql);
    }

    [Fact]
    public void Json_query_root_uses_duckdb_read_json()
    {
        const string path = "/tmp/adonet-source.json";
        using var context = new JsonContext(new DbContextOptionsBuilder<JsonContext>()
            .UseAdoNetDuckDb("Data Source=:memory:")
            .Options, path);

        var sql = context.Rows.Where(row => row.Id == 7).ToQueryString();

        Assert.Contains("read_json('/tmp/adonet-source.json')", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"Id\" = 7", sql);
    }

    [Fact]
    public void File_source_attributes_configure_entity_query_roots_and_metadata()
    {
        using var context = new AttributedParquetContext(new DbContextOptionsBuilder<AttributedParquetContext>()
            .UseAdoNetDuckDb("Data Source=:memory:").Options);

        Assert.Contains("read_parquet('/tmp/attribute.parquet')", context.Rows.ToQueryString(), StringComparison.OrdinalIgnoreCase);
        var entityType = context.Model.FindEntityType(typeof(AttributedFileRow))!;
        Assert.Equal("read_parquet", entityType.GetDuckDBFileSourceFunction());
        Assert.Equal("/tmp/attribute.parquet", entityType.GetDuckDBFileSourcePath());
        Assert.Equal("/tmp/attribute.parquet", entityType.GetParquetPath());
    }

    [Fact]
    public async Task Csv_query_root_reads_a_real_duckdb_csv_file()
    {
        const string path = "/tmp/adonet-source.csv";
        await File.WriteAllTextAsync(path, "Id,Name\n7,csv row\n", TestContext.Current.CancellationToken);
        try
        {
            await using var context = new CsvContext(new DbContextOptionsBuilder<CsvContext>().UseAdoNetDuckDb("Data Source=:memory:").Options, path);
            var row = await context.Rows.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal((7, "csv row"), (row.Id, row.Name));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Json_query_root_reads_a_real_duckdb_json_file()
    {
        const string path = "/tmp/adonet-source.json";
        await File.WriteAllTextAsync(path, "[{\"Id\":7,\"Name\":\"json row\"}]", TestContext.Current.CancellationToken);
        try
        {
            await using var context = new JsonContext(new DbContextOptionsBuilder<JsonContext>().UseAdoNetDuckDb("Data Source=:memory:").Options, path);
            var row = await context.Rows.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal((7, "json row"), (row.Id, row.Name));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("GreaterThan", ">")]
    [InlineData("LessThan", "<")]
    [InlineData("GreaterThanOrEqual", ">=")]
    [InlineData("LessThanOrEqual", "<=")]
    public void Tuple_comparison_functions_translate_to_row_value_operators(string operation, string sqlOperator)
    {
        using var context = Context(b => b.UseAdoNetDuckDb("Data Source=:memory:"));
        var sql = operation switch
        {
            "GreaterThan" => context.Blogs.Where(blog => EF.Functions.GreaterThan(ValueTuple.Create(blog.Id, blog.Name), ValueTuple.Create(5, "x"))).ToQueryString(),
            "LessThan" => context.Blogs.Where(blog => EF.Functions.LessThan(ValueTuple.Create(blog.Id, blog.Name), ValueTuple.Create(5, "x"))).ToQueryString(),
            "GreaterThanOrEqual" => context.Blogs.Where(blog => EF.Functions.GreaterThanOrEqual(ValueTuple.Create(blog.Id, blog.Name), ValueTuple.Create(5, "x"))).ToQueryString(),
            _ => context.Blogs.Where(blog => EF.Functions.LessThanOrEqual(ValueTuple.Create(blog.Id, blog.Name), ValueTuple.Create(5, "x"))).ToQueryString()
        };

        Assert.Contains($"(\"b\".\"Id\", \"b\".\"Name\") {sqlOperator} (5, 'x')", sql);
    }


    private sealed class ParquetContext(DbContextOptions<ParquetContext> options, string path) : DbContext(options)
    {
        public DbSet<FileRow> Rows => Set<FileRow>();
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<FileRow>().FromParquet(path);
    }

    private sealed class CsvContext(DbContextOptions<CsvContext> options, string path) : DbContext(options)
    {
        public DbSet<FileRow> Rows => Set<FileRow>();
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<FileRow>().FromCsv(path);
    }

    private sealed class JsonContext(DbContextOptions<JsonContext> options, string path) : DbContext(options)
    {
        public DbSet<FileRow> Rows => Set<FileRow>();
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<FileRow>().FromJsonFile(path);
    }

    private sealed class FileRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    [FromParquet("/tmp/attribute.parquet")]
    private sealed class AttributedFileRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    private sealed class AttributedParquetContext(DbContextOptions<AttributedParquetContext> options) : DbContext(options)
    {
        public DbSet<AttributedFileRow> Rows => Set<AttributedFileRow>();
    }

    // date_diff has quarter and week parts; a tick or nanosecond difference is left untranslated.
    [Fact]
    public void Date_differences_have_quarters_and_weeks_but_no_ticks_or_nanoseconds()
    {
        var functions = DuckDbDialect.Instance.Sql.Functions;

        Assert.Equal("DATE_DIFF('quarter', {0}, {1})", functions.DateDiff(DateDiffUnit.Quarter));
        Assert.Equal("DATE_DIFF('week', {0}, {1})", functions.DateDiff(DateDiffUnit.Week));
        Assert.Null(functions.DateDiff(DateDiffUnit.Tick));
        Assert.Null(functions.DateDiff(DateDiffUnit.Nanosecond));
    }
}

/// <summary>
///     A TimeSpan is an INTERVAL here, any length and sign. Where the statement doesn't fix a parameter's type, DuckDB.NET
///     1.5.6.1 converts a DbType.Time one with TimeOnly.FromTimeSpan, which refuses a negative span or one of a day or more.
/// </summary>
public class DuckDbIntervalParameterTests(DuckDbFixture fixture) : IClassFixture<DuckDbFixture>
{
    [Theory]
    [InlineData("-1.02:03:04.5")]
    [InlineData("2.00:00:00")]
    [InlineData("00:00:01")]
    public async Task Interval_arguments_of_any_length_and_sign_read_back(string text)
    {
        var span = TimeSpan.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        await using var context = fixture.CreateContext();
        var sql = "SELECT {0} AS " + fixture.Quote("Value");

        Assert.Equal(span, await context.Database.SqlQueryRaw<TimeSpan>(sql, span).SingleAsync(TestContext.Current.CancellationToken));
    }
}

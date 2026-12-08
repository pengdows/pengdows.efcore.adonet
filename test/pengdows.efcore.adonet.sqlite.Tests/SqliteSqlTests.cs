using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.sqlite.Tests;

/// <summary>SQLite's SQL shape, checked without touching a database.</summary>
public class SqliteSqlTests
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

    [Theory]
    [InlineData("DateTimeOffset")]
    [InlineData("TimeSpan")]
    [InlineData("ulong")]
    public void Order_by_converted_types_is_not_supported(string type)
    {
        using var context = new ConvertedOrderingContext(new DbContextOptionsBuilder<ConvertedOrderingContext>().UseAdoNetSqlite("Data Source=:memory:").Options);
        var exception = Assert.Throws<NotSupportedException>(() => type switch
        {
            "DateTimeOffset" => _ = context.Rows.OrderBy(row => row.Offset).ToQueryString(),
            "TimeSpan" => _ = context.Rows.OrderBy(row => row.Duration).ToQueryString(),
            _ => _ = context.Rows.OrderBy(row => row.Count).ToQueryString()
        });
        Assert.Equal($"SQLite cannot order by expressions of type '{type}'.", exception.Message);
    }

    [Theory]
    [InlineData("DateTimeOffset")]
    [InlineData("TimeSpan")]
    [InlineData("ulong")]
    public void Then_by_converted_types_is_not_supported(string type)
    {
        using var context = new ConvertedOrderingContext(new DbContextOptionsBuilder<ConvertedOrderingContext>().UseAdoNetSqlite("Data Source=:memory:").Options);
        var query = context.Rows.OrderBy(row => row.Id);
        var exception = Assert.Throws<NotSupportedException>(() => type switch
        {
            "DateTimeOffset" => _ = query.ThenBy(row => row.Offset).ToQueryString(),
            "TimeSpan" => _ = query.ThenBy(row => row.Duration).ToQueryString(),
            _ => _ = query.ThenBy(row => row.Count).ToQueryString()
        });
        Assert.Equal($"SQLite cannot order by expressions of type '{type}'.", exception.Message);
    }

    private sealed class ConvertedOrderingRow
    {
        public int Id { get; set; }
        public DateTimeOffset Offset { get; set; }
        public TimeSpan Duration { get; set; }
        public ulong Count { get; set; }
    }

    private sealed class ConvertedOrderingContext(DbContextOptions<ConvertedOrderingContext> options) : DbContext(options)
    {
        public DbSet<ConvertedOrderingRow> Rows => Set<ConvertedOrderingRow>();
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ConvertedOrderingRow>();
        }
    }

    [Fact]
    public void Uses_limit_offset()
    {
        using var context = Context(b => b.UseAdoNetSqlite("Data Source=:memory:"));

        Assert.Matches(@"LIMIT @p\w*\s+OFFSET @p\w*", PagedQuery(context));
    }

    [Fact]
    public void Offset_only_emits_no_limit_value()
    {
        using var context = Context(b => b.UseAdoNetSqlite("Data Source=:memory:"));

        Assert.Contains("LIMIT -1", context.Blogs.OrderBy(b => b.Id).Skip(5).ToQueryString());
    }

    [Fact]
    public void Bool_constants_use_dialect_literals()
    {
        using var context = Context(b => b.UseAdoNetSqlite("Data Source=:memory:"));

        Assert.Contains("TRUE AS \"Flag\"", context.Blogs.Select(b => new { b.Id, Flag = true }).ToQueryString());
    }

    [Fact]
    public void Schemas_are_dropped()
    {
        using var context = Context(b => b.UseAdoNetSqlite("Data Source=:memory:"));

        Assert.Equal("\"T\"", context.GetService<ISqlGenerationHelper>().DelimitIdentifier("T", "dbo"));
    }

    [Fact]
    public void Registered_dialect_is_found_from_the_factory_connection_and_data_source()
    {
        SqliteDbContextOptionsBuilderExtensions.RegisterDialect();
        using var connection = new SqliteConnection("Data Source=:memory:");
        using var dataSource = SqliteFactory.Instance.CreateDataSource("Data Source=:memory:");

        using var fromFactory = Context(b => b.UseAdoNet(SqliteFactory.Instance, "Data Source=:memory:"));
        using var fromConnection = Context(b => b.UseAdoNet(connection));
        using var fromDataSource = Context(b => b.UseAdoNet(dataSource));

        Assert.All([fromFactory, fromConnection, fromDataSource], c => Assert.Same(SqliteDialect.Instance, c.GetService<IAdoNetDialect>()));
    }
}

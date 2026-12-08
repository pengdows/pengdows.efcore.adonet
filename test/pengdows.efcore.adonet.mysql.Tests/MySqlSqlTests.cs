using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.mysql.Tests;

public class MySqlSqlTests
{
    [Fact]
    public void Identifiers_are_quoted_with_backticks_and_no_session_setup_is_needed()
    {
        Assert.Equal("`", MySqlDialect.Instance.Sql.IdentifierQuotePrefix);
        Assert.Equal("`", MySqlDialect.Instance.Sql.IdentifierQuoteSuffix);
        Assert.Null(MySqlDialect.Instance.Sql.SessionSetup);
        Assert.Null(MySqlDialect.NoBackslashEscapes.Sql.SessionSetup);
    }

    [Fact]
    public void Connection_options_disable_affected_rows_mode_for_concurrency()
    {
        Assert.Equal("false", MySqlDialect.Instance.Sql.ConnectionOptions["Use Affected Rows"]);
        Assert.Equal("false", MySqlDialect.NoBackslashEscapes.Sql.ConnectionOptions["Use Affected Rows"]);
    }

    private static BlogContext Context(Action<DbContextOptionsBuilder> configure)
    {
        var builder = new DbContextOptionsBuilder<BlogContext>().AllowManyDialects();
        configure(builder);
        return new BlogContext(builder.Options);
    }

    private static string PagedQuery(BlogContext context)
    {
        var name = "x";
        return context.Blogs.Where(b => b.Name == name).OrderBy(b => b.Id).Skip(5).Take(10).ToQueryString();
    }

    public class Server
    {
        public int Id { get; set; }
        public System.Net.IPAddress? Address { get; set; }
    }

    private sealed class ServerContext(DbContextOptions<ServerContext> options) : DbContext(options)
    {
        public DbSet<Server> Servers => Set<Server>();
    }

    // CAST(x AS CHAR(n)) takes the connection's collation as strongly as a column has its own, so against a column in another
    // collation it fails ("Illegal mix of collations": MariaDB 11's utf8mb4_uca1400_ai_ci beside MySqlConnector's
    // utf8mb4_general_ci). CONCAT yields to the column, and LEFT keeps the truncation to n.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_sized_text_cast_yields_to_the_columns_collation(bool mariaDb)
    {
        using var context = new ServerContext(new DbContextOptionsBuilder<ServerContext>().AllowManyDialects()
            .UseAdoNetMySqlWithoutDetection("Server=localhost", o => o.UseDialect(mariaDb ? MySqlDialect.MariaDb : MySqlDialect.Instance))
            .Options);

        var sql = context.Servers.Where(s => s.Address == System.Net.IPAddress.Loopback).ToQueryString();

        Assert.Contains("= LEFT(CONCAT('127.0.0.1'), 45)", sql);
    }

    [Fact]
    public void Uses_backticks_and_a_limit_for_offset_only()
    {
        using var context = Context(b => b.UseAdoNetMySqlWithoutDetection("Server=localhost"));

        var sql = context.Blogs.OrderBy(b => b.Id).Skip(5).ToQueryString();

        Assert.Contains($"FROM {Q}Blogs{Q} AS {Q}b{Q}", sql);
        Assert.Matches(@"LIMIT 18446744073709551615\s+OFFSET @p", sql);
    }
}

/// <summary>
///     MySQL's TIMESTAMP and DATETIME hold a DateTime or a DateTimeOffset (its UTC instant), as both MySQL EF providers map
///     them; ISO's TIMESTAMP holds a DateTime only. A model naming either for a DateTimeOffset maps.
/// </summary>
public class MySqlDateTimeOffsetColumnTests
{
    public class Stamped
    {
        public int Id { get; set; }
        public DateTimeOffset Created { get; set; }
        public DateTimeOffset Changed { get; set; }
    }

    private sealed class StampedContext(DbContextOptions<StampedContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Stamped>(b =>
            {
                b.Property(e => e.Created).HasColumnType("timestamp(6)");
                b.Property(e => e.Changed).HasColumnType("datetime(3)");
            });
    }

    [Fact]
    public void A_date_time_offset_maps_to_a_timestamp_or_datetime_column()
    {
        using var context = new StampedContext(new DbContextOptionsBuilder<StampedContext>().AllowManyDialects().UseAdoNetMySqlWithoutDetection("Server=localhost").Options);

        var script = context.Database.GenerateCreateScript();

        Assert.Contains("`Created` timestamp(6) NOT NULL", script);
        Assert.Contains("`Changed` datetime(3) NOT NULL", script);
    }
}

/// <summary>
///     SingleStore speaks MySQL but accepts SAVEPOINT and ROLLBACK TO SAVEPOINT and ignores them, so rolled-back work is
///     committed. MySqlConnector reports savepoints there anyway (it declined to tell servers apart:
///     https://github.com/mysql-net/MySqlConnector/issues/1677), so the dialect says there are none.
/// </summary>
public class SingleStoreSavepointTests
{
    [Fact]
    public async Task SingleStore_has_no_savepoints_whatever_the_driver_reports()
    {
        await using var context = new BlogContext(new DbContextOptionsBuilder<BlogContext>().AllowManyDialects()
            .UseAdoNetMySqlWithoutDetection("Server=localhost", o => o.UseDialect(MySqlDialect.SingleStore))
            .Options);

        Assert.Equal("SingleStore", MySqlDialect.SingleStore.Name);
        Assert.Null(MySqlDialect.SingleStore.Sql.Savepoints);
        Assert.NotNull(MySqlDialect.Instance.Sql.Savepoints);
        Assert.Same(MySqlDialect.SingleStore, context.GetService<IAdoNetDialect>());
    }
}

/// <summary>
///     MySQL takes no literal default on a TEXT, BLOB, JSON or GEOMETRY column, but since 8.0.13 takes an expression default:
///     a default on one of those is written in parentheses; other columns keep the plain literal. Behaviour reference:
///     Pomelo's MySqlMigrationsSqlGenerator.DefaultValue (adapted).
/// </summary>
public class MySqlDefaultValueTests
{
    private static string Sql(string columnType, object? defaultValue = null, string? defaultValueSql = null)
    {
        using var context = new BlogContext(new DbContextOptionsBuilder<BlogContext>().AllowManyDialects().UseAdoNetMySqlWithoutDetection("Server=localhost").Options);
        var operation = new Microsoft.EntityFrameworkCore.Migrations.Operations.AddColumnOperation
        {
            Table = "T", Name = "C", ClrType = typeof(string), ColumnType = columnType, DefaultValue = defaultValue, DefaultValueSql = defaultValueSql
        };
        return string.Join("", context.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator>().Generate([operation]).Select(c => c.CommandText));
    }

    [Theory]
    [InlineData("LONGTEXT")]
    [InlineData("text")]
    [InlineData("MEDIUMBLOB")]
    [InlineData("JSON")]
    public void A_default_on_a_text_blob_or_json_column_is_an_expression(string columnType)
        => Assert.Contains($"{columnType} DEFAULT ('Banana Joe')", Sql(columnType, "Banana Joe"));

    [Fact]
    public void A_default_sql_on_a_text_column_is_parenthesized_once()
    {
        Assert.Contains("LONGTEXT DEFAULT (UUID())", Sql("LONGTEXT", defaultValueSql: "UUID()"));
        Assert.Contains("LONGTEXT DEFAULT (UUID())", Sql("LONGTEXT", defaultValueSql: "(UUID())"));
    }

    [Fact]
    public void Other_columns_keep_a_plain_literal_default()
        => Assert.Contains("VARCHAR(20) DEFAULT 'Banana Joe'", Sql("VARCHAR(20)", "Banana Joe"));
}

/// <summary>
///     InnoDB wants an AUTO_INCREMENT column to lead an index; in a composite key led by another column (an owned
///     collection's owner key, then its own number) it doesn't, so the column gets a unique constraint of its own. Behaviour
///     reference: Pomelo's MySqlMigrationsSqlGenerator (adapted).
/// </summary>
public class MySqlAutoIncrementKeyTests
{
    private static string Sql(params string[] primaryKey)
    {
        using var context = new BlogContext(new DbContextOptionsBuilder<BlogContext>().AllowManyDialects().UseAdoNetMySqlWithoutDetection("Server=localhost").Options);
        var owner = new Microsoft.EntityFrameworkCore.Migrations.Operations.AddColumnOperation { Table = "Lines", Name = "OwnerId", ClrType = typeof(int) };
        var id = new Microsoft.EntityFrameworkCore.Migrations.Operations.AddColumnOperation { Table = "Lines", Name = "Id", ClrType = typeof(int) };
        id.AddAnnotation(AdoNetAnnotationNames.Identity, true);
        var create = new Microsoft.EntityFrameworkCore.Migrations.Operations.CreateTableOperation
        {
            Name = "Lines",
            Columns = { owner, id },
            PrimaryKey = new Microsoft.EntityFrameworkCore.Migrations.Operations.AddPrimaryKeyOperation { Table = "Lines", Name = "PK_Lines", Columns = primaryKey }
        };
        return string.Join("", context.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator>().Generate([create]).Select(c => c.CommandText));
    }

    [Fact]
    public void An_auto_increment_column_after_the_first_key_column_leads_a_unique_constraint()
        => Assert.Contains($"UNIQUE ({Q}Id{Q})", Sql("OwnerId", "Id"));

    [Fact]
    public void An_auto_increment_column_that_leads_the_key_needs_nothing_more()
        => Assert.DoesNotContain("UNIQUE", Sql("Id", "OwnerId"));
}

/// <summary>
///     A column type named in the model is written as named: Pomelo writes HasColumnType("boolean") as the invalid
///     boolean(1) (https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql/issues/2045). Upstream bug matrix:
///     docs/upstream-bugs/MATRIX.md.
/// </summary>
public class MySqlNamedColumnTypeTests
{
    public class Flagged
    {
        public int Id { get; set; }
        public bool Flag { get; set; }
        public bool Other { get; set; }
    }

    private sealed class FlaggedContext(DbContextOptions<FlaggedContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Flagged>(b =>
            {
                b.Property(e => e.Flag).HasColumnType("boolean");
                b.Property(e => e.Other).HasColumnType("bool");
            });
    }

    [Fact]
    public void A_boolean_column_type_is_written_as_named()
    {
        using var context = new FlaggedContext(new DbContextOptionsBuilder<FlaggedContext>().AllowManyDialects().UseAdoNetMySqlWithoutDetection("Server=localhost").Options);
        var script = context.Database.GenerateCreateScript();

        Assert.Contains($"{Q}Flag{Q} boolean NOT NULL", script);
        Assert.Contains($"{Q}Other{Q} bool NOT NULL", script);
    }
}

/// <summary>
///     MariaDB speaks MySQL's dialect but has no LATERAL derived tables (MDEV-19078), writes a table value constructor's rows
///     as plain <c>(...)</c> without <c>ROW</c>, and has no JSON type to CAST to: JSON is an alias of LONGTEXT, and a JSON
///     function's result is what JSON_SET takes as JSON rather than as a string.
/// </summary>
public class MariaDbSqlTests
{
    [Fact]
    public void MariaDb_has_no_lateral_joins_rows_without_ROW_and_json_from_a_json_function()
    {
        Assert.Equal("MariaDB", MySqlDialect.MariaDb.Name);
        Assert.Null(MySqlDialect.MariaDb.Sql.LateralJoins);
        Assert.False(MySqlDialect.MariaDb.Sql.SupportsOuterReferencesInDerivedTables);
        Assert.True(MySqlDialect.Instance.Sql.SupportsOuterReferencesInDerivedTables);
        Assert.Equal("", MySqlDialect.MariaDb.Sql.ValuesRowPrefix);
        Assert.Equal("JSON_COMPACT({0})", MySqlDialect.MariaDb.Sql.Json!.FromText);
        Assert.Equal("JSON_EQUALS({0}, {1})", MySqlDialect.MariaDb.Sql.Json!.Equality);
        Assert.Null(MySqlDialect.Instance.Sql.Json!.Equality);
        Assert.NotNull(MySqlDialect.Instance.Sql.LateralJoins);
        Assert.Equal("ROW", MySqlDialect.Instance.Sql.ValuesRowPrefix);
    }

    // MariaDB's spatial functions: ST_GeomFromText without MySQL's axis-order option (its x is always the longitude),
    // ST_NumInteriorRings without the singular synonym, and no ST_IsValid; its REGEXP is PCRE, with no REGEXP_LIKE, and
    // (?-i) makes it case-sensitive whatever the collation.
    [Fact]
    public void MariaDb_writes_its_own_spatial_and_regex_functions()
    {
        var spatial = MySqlDialect.MariaDb.Sql.Spatial!;
        Assert.Equal("ST_GeomFromText({0}, {1})", spatial.FromText);
        Assert.Equal("ST_NumInteriorRings({0})", spatial.Functions["NumInteriorRings"]);
        Assert.Null(spatial.Functions["IsValid"]);
        Assert.Equal("CASE WHEN {1} = '' THEN TRUE ELSE {0} REGEXP CONCAT('(?-i)', {1}) END", MySqlDialect.MariaDb.Sql.Functions.RegexIsMatch);
        Assert.Contains("REGEXP_LIKE", MySqlDialect.Instance.Sql.Functions.RegexIsMatch);
    }

    // MariaDB answers ST_IsClosed, ST_IsSimple and ST_IsRing of a NULL geometry with -1 (its error value), which reads as
    // true; a NULL geometry is neither closed nor simple, so the answer is NULL, as MySQL gives.
    [Theory]
    [InlineData("IsClosed")]
    [InlineData("IsSimple")]
    [InlineData("IsRing")]
    public void MariaDb_answers_a_null_geometrys_predicates_with_null(string member)
    {
        var template = MySqlDialect.MariaDb.Sql.Spatial!.Functions[member]!;

        Assert.StartsWith("CASE WHEN {0} IS NULL THEN NULL ELSE ", template);
        Assert.DoesNotContain("IS NULL THEN NULL", MySqlDialect.Instance.Sql.Spatial!.Functions.GetValueOrDefault(member) ?? "");
    }

    // MariaDB's CAST of "2000-01-01T12:34:56-08:00" to DATETIME, and its JSON_TABLE, ignore the offset (12:34:56, not
    // 20:34:56 UTC); MySQL applies it. MariaDB's dialect subtracts the offset itself, in minutes, which unlike CONVERT_TZ
    // isn't limited to the TIMESTAMP range.
    [Fact]
    public void MariaDb_applies_the_offset_of_a_json_date_time_offset()
    {
        var template = MySqlDialect.MariaDb.Sql.Json!.DateTimeOffsetFromText!;

        Assert.Contains("REGEXP '[+-][0-9][0-9]:[0-9][0-9]$'", template);
        Assert.Contains("- INTERVAL", template);
        Assert.Null(MySqlDialect.Instance.Sql.Json!.DateTimeOffsetFromText);
    }

    [Fact]
    public void A_query_with_a_lateral_join_is_refused_on_MariaDb()
    {
        using var context = new BlogContext(new DbContextOptionsBuilder<BlogContext>().AllowManyDialects()
            .UseAdoNetMySqlWithoutDetection("Server=localhost", o => o.UseDialect(MySqlDialect.MariaDb))
            .Options);

        Assert.ThrowsAny<InvalidOperationException>(
            () => context.Blogs
                .SelectMany(b => context.Posts.Where(p => p.Id > b.Id).OrderBy(p => p.Id).Take(1), (b, p) => new { b.Id, p.Title })
                .ToQueryString());
    }
}

public class MySqlBinaryRowVersionTests
{
    public class Note
    {
        public int Id { get; set; }

        [System.ComponentModel.DataAnnotations.Timestamp]
        public byte[] Version { get; set; } = [];
    }

    private sealed class NoteContext(DbContextOptions<NoteContext> options) : DbContext(options)
    {
        public DbSet<Note> Notes => Set<Note>();
    }

    private static NoteContext Context()
        => new(new DbContextOptionsBuilder<NoteContext>().AllowManyDialects().UseAdoNetMySqlWithoutDetection("Server=localhost").Options);

    // MySQL has no rowversion type: a byte[] row version is a TIMESTAMP(6) the server sets on every insert and update, as
    // a DateTime one is, read as eight bytes. Found running EF's OptimisticConcurrency tests through Pomelo's suite, whose
    // F1 model's byte[] [Timestamp] was a plain VARBINARY no one changed, so no conflict was ever seen.
    [Fact]
    public void A_byte_array_row_version_is_a_timestamp_the_server_sets()
    {
        using var context = Context();

        Assert.Contains(
            "`Version` timestamp(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6) ON UPDATE CURRENT_TIMESTAMP(6)",
            context.Database.GenerateCreateScript());
    }

    [Fact]
    public void A_byte_array_row_version_reads_the_timestamp_as_bytes_and_back()
    {
        using var context = Context();
        var converter = context.Model.FindEntityType(typeof(Note))!.FindProperty(nameof(Note.Version))!.GetTypeMapping().Converter!;
        var stamp = new DateTime(2026, 10, 29, 12, 34, 56, 789).AddTicks(1230);

        var bytes = (byte[])converter.ConvertFromProvider(stamp)!;

        Assert.Equal(8, bytes.Length);
        Assert.Equal(stamp, converter.ConvertToProvider(bytes));
    }
}

using Microsoft.EntityFrameworkCore;
using pengdows.efcore.adonet.Storage;

namespace pengdows.efcore.adonet.mysql.Tests;

/// <summary>TIME holds -838:59:59 to 838:59:59, as hours, minutes and seconds: days are written as hours.</summary>
public class MySqlLiteralTests
{
    private sealed class TimeContext(DbContextOptions<TimeContext> options) : DbContext(options)
    {
        public DbSet<TimedRow> Rows => Set<TimedRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<TimedRow>().Property(row => row.Value).HasColumnType("TIME(6)");
    }

    private sealed class TimedRow
    {
        public int Id { get; set; }
        public TimeSpan Value { get; set; }
    }

    public static TheoryData<TimeSpan, string> Literals => new()
    {
        { new TimeSpan(0, 1, 2, 3), "TIME '01:02:03'" },
        { new TimeSpan(0, 1, 2, 3, 500), "TIME '01:02:03.500000'" },
        { new TimeSpan(1, 2, 0, 0), "TIME '26:00:00'" },
        { -new TimeSpan(1, 1, 30, 0), "TIME '-25:30:00'" },
        { new TimeSpan(34, 22, 59, 59), "TIME '838:59:59'" }
    };

    [Theory]
    [MemberData(nameof(Literals))]
    public void Time_spans_are_written_as_hours(TimeSpan value, string literal)
        => Assert.Equal(literal, MySqlDialect.Instance.TypeMappings.FormatLiteral(value, "TIME(6)", "unused"));

    [Fact]
    public void Time_spans_outside_the_time_range_are_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => MySqlDialect.Instance.TypeMappings.FormatLiteral(new TimeSpan(35, 0, 0, 0), "TIME(6)", "unused"));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => MySqlDialect.Instance.TypeMappings.FormatLiteral(-new TimeSpan(35, 0, 0, 0), "TIME(6)", "unused"));
    }

    [Fact]
    public void A_time_constant_uses_the_time_column_mapping()
    {
        using var context = new TimeContext(new DbContextOptionsBuilder<TimeContext>()
            .AllowManyDialects().UseAdoNetMySqlWithoutDetection("Server=localhost").Options);

        var sql = context.Rows.Where(row => row.Value == new TimeSpan(0, 1, 2, 3)).ToQueryString();

        Assert.Contains("TIME '01:02:03'", sql);
    }

    [Fact]
    public void SingleStore_temporal_literals_use_implicit_string_conversion()
    {
        var mappings = MySqlDialect.SingleStore.TypeMappings;

        Assert.Equal("'2026-12-05 12:34:56.123456'", mappings.FormatLiteral(
            new DateTime(2026, 12, 5, 12, 34, 56).AddTicks(1_234_560), "DATETIME(6)", "unused"));
        Assert.Equal("'2026-12-05 12:34:56.123456'", mappings.FormatLiteral(
            new DateTimeOffset(2026, 12, 5, 12, 34, 56, TimeSpan.Zero).AddTicks(1_234_560), "DATETIME(6)", "unused"));
        Assert.Equal("'2026-12-05'", mappings.FormatLiteral(new DateOnly(2026, 12, 5), "DATE", "unused"));
        Assert.Equal("'12:34:56.123456'", mappings.FormatLiteral(
            new TimeOnly(12, 34, 56).Add(TimeSpan.FromTicks(1_234_560)), "TIME(6)", "unused"));
        Assert.Equal("'25:30:00'", mappings.FormatLiteral(new TimeSpan(1, 1, 30, 0), "TIME(6)", "unused"));

        // EF's TimeSpanTypeMapping formats its base literal as `time '…'`; the dialect must replace it with the
        // implicit string conversion SingleStore accepts.
        Assert.Equal("'25:30:00'", new AdoNetTimeSpanTypeMapping("TIME(6)", mappings)
            .GenerateSqlLiteral(new TimeSpan(1, 1, 30, 0)));
    }
}

/// <summary>
///     Backslash escapes string characters in MySQL unless the server's sql_mode has NO_BACKSLASH_ESCAPES; a dialect for
///     each, since doubling a backslash in that mode stores two.
/// </summary>
public class MySqlBackslashTests(MySqlFixture fixture) : IClassFixture<MySqlFixture>
{
    [Fact]
    public void Backslashes_are_doubled_only_where_they_escape()
    {
        Assert.Equal(@"'a\\b''c'", MySqlDialect.Instance.Sql.StringLiteral(@"a\b'c"));
        Assert.Equal(@"'a\b''c'", MySqlDialect.NoBackslashEscapes.Sql.StringLiteral(@"a\b'c"));
    }

    // Inside single quotes a double quote is plain text, with or without ANSI_QUOTES: only the backslash and the quote escape.
    [Fact]
    public void Double_quotes_are_left_as_they_are()
    {
        Assert.Equal("'a\"b'", MySqlDialect.Instance.Sql.StringLiteral("a\"b"));
        Assert.Equal("'a\"b'", MySqlDialect.NoBackslashEscapes.Sql.StringLiteral("a\"b"));
    }

    [Fact]
    public async Task A_server_without_backslash_escapes_matches_backslash_constants()
    {
        // Testcontainers' root has the user's password; SET GLOBAL needs it.
        var root = new MySqlConnector.MySqlConnectionStringBuilder(fixture.ConnectionString) { UserID = "root" };
        await using (var connection = new MySqlConnector.MySqlConnection(root.ConnectionString))
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var command = new MySqlConnector.MySqlCommand("SET GLOBAL sql_mode = CONCAT(@@GLOBAL.sql_mode, ',NO_BACKSLASH_ESCAPES')", connection);
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        // The dialect no longer scrubs NO_BACKSLASH_ESCAPES off every session it touches, so this GLOBAL change now reaches
        // every connection made after it, including ones meant for MySqlDialect.Instance. That is the real-world version of
        // the correctness risk of no longer forcing the server's mode: a dialect instance is only correct for a server
        // actually in the mode it assumes.
        await fixture.ResetAsync();
        await using (var insertConnection = new MySqlConnector.MySqlConnection(fixture.ConnectionString))
        {
            await insertConnection.OpenAsync(TestContext.Current.CancellationToken);
            await using (var setup = insertConnection.CreateCommand())
            {
                // The dialect no longer forces this: match the server to MySqlDialect.NoBackslashEscapes's assumption directly.
                setup.CommandText = "SET SESSION sql_mode = CONCAT_WS(',', NULLIF(@@SESSION.sql_mode, ''), 'NO_BACKSLASH_ESCAPES')";
                await setup.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            }

            await using var insert = insertConnection.CreateCommand();
            insert.CommandText =
                "INSERT INTO `Blogs` (`Name`, `IsActive`, `Rating`, `CreatedAt`, `ExternalId`) "
                + "VALUES ('a\\b', 1, 1, '2024-01-01', '0f8fad5b-d9cb-469f-a165-70867728950e')";
            await insert.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        await using var context = new pengdows.efcore.adonet.Testing.BlogContext(
            new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<pengdows.efcore.adonet.Testing.BlogContext>().AllowManyDialects()
                .UseAdoNet(MySqlConnector.MySqlConnectorFactory.Instance, fixture.ConnectionString, MySqlDialect.NoBackslashEscapes)
                .Options);

        Assert.Equal(1, await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(
            context.Blogs, b => b.Name == Microsoft.EntityFrameworkCore.EF.Constant(@"a\b"), TestContext.Current.CancellationToken));
    }
}

/// <summary>MySQL's CAST takes only its own targets (SIGNED, UNSIGNED, CHAR, DECIMAL, DOUBLE...), not column types.</summary>
public class MySqlCastTests
{
    [Theory]
    [InlineData("BIGINT", "SIGNED")]
    [InlineData("INT", "SIGNED")]
    [InlineData("INTEGER", "SIGNED")]
    [InlineData("SMALLINT", "SIGNED")]
    [InlineData("TINYINT(1)", "SIGNED")]
    [InlineData("TINYINT UNSIGNED", "UNSIGNED")]
    [InlineData("BIGINT UNSIGNED", "UNSIGNED")]
    [InlineData("DECIMAL(18,2)", "DECIMAL(18,2)")]
    [InlineData("DOUBLE", "DOUBLE")]
    [InlineData("FLOAT", "FLOAT")]
    [InlineData("LONGTEXT", "CHAR")]
    [InlineData("VARCHAR(50)", "CHAR(50)")]
    [InlineData("CHAR(36)", "CHAR(36)")]
    [InlineData("DATETIME(6)", "DATETIME(6)")]
    [InlineData("DATE", "DATE")]
    [InlineData("TIME(6)", "TIME(6)")]
    [InlineData("LONGBLOB", "BINARY")]
    [InlineData("VARBINARY(16)", "BINARY(16)")]
    [InlineData("JSON", "JSON")]
    public void Casts_name_mysqls_targets(string storeType, string target)
        => Assert.Equal(target, MySqlDialect.Instance.TypeMappings.CastTarget(storeType));
}

/// <summary>The column type a sized or fixed-length property gets: fixed-length is CHAR and BINARY, however it is sized.</summary>
public class MySqlSizedStoreTypeTests
{
    [Theory]
    [InlineData(typeof(string), 10, false, "VARCHAR(10)")]
    [InlineData(typeof(string), 10, true, "CHAR(10)")]
    [InlineData(typeof(string), 16383, false, "VARCHAR(16383)")]
    [InlineData(typeof(string), 16384, false, "LONGTEXT")]
    [InlineData(typeof(string), -1, false, "LONGTEXT")]
    [InlineData(typeof(byte[]), 16, false, "VARBINARY(16)")]
    [InlineData(typeof(byte[]), 16, true, "BINARY(16)")]
    [InlineData(typeof(byte[]), 7999, false, "VARBINARY(7999)")]
    [InlineData(typeof(byte[]), 8000, false, "LONGBLOB")]
    public void A_sized_property_takes_the_type_its_size_and_length_kind_call_for(Type clrType, int size, bool fixedLength, string storeType)
        => Assert.Equal(storeType, MySqlDialect.Instance.TypeMappings.GetStoreType(clrType, new StoreTypeFacets(Size: size, FixedLength: fixedLength)));

    public class Coded
    {
        public int Id { get; set; }
        public string Code { get; set; } = "";
        public byte[] Hash { get; set; } = [];
        public string Name { get; set; } = "";
    }

    private sealed class CodedContext(DbContextOptions<CodedContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Coded>(b =>
            {
                b.Property(e => e.Code).HasMaxLength(10).IsFixedLength();
                b.Property(e => e.Hash).HasMaxLength(16).IsFixedLength();
                b.Property(e => e.Name).HasMaxLength(40);
            });
    }

    [Fact]
    public void A_fixed_length_property_is_created_as_a_fixed_length_column()
    {
        using var context = new CodedContext(new DbContextOptionsBuilder<CodedContext>().AllowManyDialects().UseAdoNetMySqlWithoutDetection("Server=localhost").Options);

        var script = context.Database.GenerateCreateScript();

        Assert.Contains("`Code` CHAR(10) NOT NULL", script);
        Assert.Contains("`Hash` BINARY(16) NOT NULL", script);
        Assert.Contains("`Name` VARCHAR(40) NOT NULL", script);
    }
}

using Microsoft.Data.Sqlite;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using pengdows.efcore.adonet.Testing;
using System.Transactions;

namespace pengdows.efcore.adonet.sqlite.Tests;

/// <summary>
///     What creating and deleting a SQLite database does beyond the shared <c>DatabaseCreatorConformanceTests</c>: the file is
///     made in write-ahead-log mode, and a database in memory or still open elsewhere is deleted all the same.
/// </summary>
/// <remarks>
///     Covers Microsoft's <c>SqliteDatabaseCreatorTest</c> (<c>Create_sets_journal_mode_to_wal</c>,
///     <c>Delete_works_for_in_memory_database</c>, <c>Delete_works_even_when_different_connection_exists_to_same_file</c>).
///     Runs on: SQLite (provider-only: journal modes, in-memory databases and file locks are SQLite's). Behaviour reference
///     (not copied): https://github.com/dotnet/efcore/blob/v10.0.11/test/EFCore.Sqlite.FunctionalTests/SqliteDatabaseCreatorTest.cs
/// </remarks>
public class SqliteDatabaseTests
{
    [Fact]
    public void Saving_inside_an_ambient_transaction_throws_the_warning_by_default()
    {
        using var context = new BlogContext(new DbContextOptionsBuilder<BlogContext>().UseAdoNetSqlite("Data Source=:memory:").Options);
        context.Database.EnsureCreated();
        context.Blogs.Add(new Blog { Name = "ambient" });
        using var transaction = new TransactionScope();

        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    private static CancellationToken Ct
        => TestContext.Current.CancellationToken;

    private static string NewFile()
        => Path.Combine(Path.GetTempPath(), $"adonet-sqlite-{Guid.NewGuid():N}.db");

    private static BlogContext Context(string connectionString)
        => new(new DbContextOptionsBuilder<BlogContext>().UseAdoNetSqlite(connectionString).Options);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_created_database_keeps_a_write_ahead_log(bool async)
    {
        var path = NewFile();
        await using (var context = Context($"Data Source={path}"))
        {
            var creator = context.GetService<IRelationalDatabaseCreator>();
            if (async)
            {
                await creator.CreateAsync(Ct);
            }
            else
            {
                creator.Create();
            }
        }

        await using var connection = new SqliteConnection($"Data Source={path}");
        await connection.OpenAsync(Ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode";
        Assert.Equal("wal", (string?)await command.ExecuteScalarAsync(Ct));

        await connection.CloseAsync();
        await using var cleanup = Context($"Data Source={path}");
        await cleanup.Database.EnsureDeletedAsync(Ct);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_database_still_open_elsewhere_is_deleted_with_its_companion_files(bool async)
    {
        var path = NewFile();
        await using var context = Context($"Data Source={path}");
        if (async)
        {
            await context.Database.EnsureCreatedAsync(Ct);
        }
        else
        {
            context.Database.EnsureCreated();
        }

        await using var other = new SqliteConnection($"Data Source={path}");
        if (async)
        {
            await other.OpenAsync(Ct);
        }
        else
        {
            other.Open();
        }

        Assert.True(async ? await context.Database.EnsureDeletedAsync(Ct) : context.Database.EnsureDeleted());

        Assert.False(File.Exists(path));
        Assert.False(File.Exists(path + "-wal"));
        Assert.False(File.Exists(path + "-shm"));
    }

    [Fact]
    public async Task A_database_in_memory_always_exists_and_deleting_it_succeeds()
    {
        await using var context = Context("Data Source=:memory:");

        Assert.True(await context.Database.EnsureCreatedAsync(Ct));
        Assert.True(await context.Database.EnsureDeletedAsync(Ct));
    }

    [Fact]
    public async Task Decimal_precision_round_trips_large_values_asynchronously()
    {
        var path = NewFile();
        var connectionString = $"Data Source={path}";
        var expected = new[]
        {
            99999999999999.9999m,
            -99999999999999.9999m
        };

        await using (var write = new PrecisionDecimalContext(connectionString))
        {
            await write.Database.EnsureCreatedAsync(Ct);
            write.Values.AddRange(expected.Select(amount => new PrecisionDecimalValue { Amount = amount }));
            await write.SaveChangesAsync(Ct);
        }

        await using (var verify = new PrecisionDecimalContext(connectionString))
        {
            var actual = await verify.Values.AsNoTracking()
                .OrderBy(value => value.Id)
                .Select(value => value.Amount)
                .ToArrayAsync(Ct);
            Assert.Equal(expected, actual);
            await verify.Database.EnsureDeletedAsync(Ct);
        }
    }

    [Fact]
    public void Decimal_precision_round_trips_large_values_synchronously()
    {
        var path = NewFile();
        var connectionString = $"Data Source={path}";
        var expected = new[]
        {
            99999999999999.9999m,
            -99999999999999.9999m
        };

        using (var write = new PrecisionDecimalContext(connectionString))
        {
            write.Database.EnsureCreated();
            write.Values.AddRange(expected.Select(amount => new PrecisionDecimalValue { Amount = amount }));
            write.SaveChanges();
        }

        using (var verify = new PrecisionDecimalContext(connectionString))
        {
            var actual = verify.Values.AsNoTracking()
                .OrderBy(value => value.Id)
                .Select(value => value.Amount)
                .ToArray();
            Assert.Equal(expected, actual);
            verify.Database.EnsureDeleted();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Decimal_functions_are_available_on_an_already_open_external_connection(bool legacy)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(Ct);
        SqliteDialect.Instance.InitializeConnection(connection);
        await using var context = new PrecisionDecimalContext(connection, legacy ? LegacySqliteDialect.Instance : SqliteDialect.Instance);
        await context.Database.EnsureCreatedAsync(Ct);
        context.Values.AddRange(
            new PrecisionDecimalValue { Amount = 2m },
            new PrecisionDecimalValue { Amount = 10m });
        await context.SaveChangesAsync(Ct);

        var ordered = await context.Values.OrderBy(value => value.Amount).Select(value => value.Amount).ToArrayAsync(Ct);

        Assert.Equal([2m, 10m], ordered);
    }

    [Fact]
    public async Task Sqlite_specific_hex_and_substr_functions_execute_on_the_engine()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(Ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT hex(X'0AFF'), substr(X'0AFF', 2, 1), unhex('0AFF'), sqlite_version();";
        await using var reader = await command.ExecuteReaderAsync(Ct);
        Assert.True(await reader.ReadAsync(Ct));

        Assert.Equal("0AFF", reader.GetString(0));
        Assert.Equal(new byte[] { 0xFF }, (byte[])reader.GetValue(1));
        Assert.Equal(new byte[] { 0x0A, 0xFF }, (byte[])reader.GetValue(2));
        Assert.Matches(@"^\d+\.\d+\.\d+$", reader.GetString(3));
    }

    [Fact]
    public async Task Sqlite_replace_returns_the_space_literal_unchanged()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(Ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT hex(replace(hex(zeroblob(20)), '00', ' '));";

        Assert.Equal("2020202020202020202020202020202020202020", (string?)await command.ExecuteScalarAsync(Ct));
    }

    [Fact]
    public async Task Sqlite_ef_raw_scalar_preserves_spaces_returned_by_sqlite()
    {
        await using var context = Context("Data Source=:memory:");
        var actual = await context.Database.SqlQueryRaw<string>("SELECT replace(hex(zeroblob(6)), '00', ' ') AS Value").SingleAsync(Ct);

        Assert.Equal("      ", actual);
    }

    [Fact]
    public async Task Decimal_text_values_compare_and_order_numerically()
    {
        var path = NewFile();
        var connectionString = $"Data Source={path}";
        await using (var write = new PrecisionDecimalContext(connectionString))
        {
            await write.Database.EnsureCreatedAsync(Ct);
            write.Values.AddRange(new PrecisionDecimalValue { Amount = 2m }, new PrecisionDecimalValue { Amount = 2m }, new PrecisionDecimalValue { Amount = 123456789012345.1234m });
            await write.SaveChangesAsync(Ct);
        }

        await using (var read = new PrecisionDecimalContext(connectionString))
        {
            var orderedSql = read.Values.AsNoTracking().OrderBy(value => value.Amount).Select(value => value.Amount).ToQueryString();
            var thenOrderedSql = read.Values.AsNoTracking().OrderBy(value => value.Id).ThenBy(value => value.Amount)
                .Select(value => value.Amount).ToQueryString();
            Assert.Contains("ORDER BY", orderedSql);
            Assert.Contains("ORDER BY", thenOrderedSql);
            var ordered = await read.Values.AsNoTracking().OrderBy(value => value.Amount)
                .Select(value => value.Amount).ToArrayAsync(Ct);
            var greaterThanThree = await read.Values.AsNoTracking().Where(value => value.Amount > 3m)
                .Select(value => value.Amount).ToArrayAsync(Ct);
            var exactSum = await read.Values.AsNoTracking().Where(value => value.Amount > 3m)
                .Select(value => value.Amount + 0.0001m).SingleAsync(Ct);
            var arithmetic = await read.Values.AsNoTracking().Where(value => value.Amount > 3m)
                .Select(value => new
                {
                    Difference = value.Amount - 0.0001m,
                    Product = value.Amount * 1.0001m,
                    Quotient = value.Amount / 3m,
                    Remainder = value.Amount % 1m,
                    Negated = -value.Amount
                }).SingleAsync(Ct);
            var sum = await read.Values.AsNoTracking().Select(value => value.Amount).SumAsync(Ct);
            var average = await read.Values.AsNoTracking().Select(value => value.Amount).AverageAsync(Ct);
            var minimum = await read.Values.AsNoTracking().Select(value => value.Amount).MinAsync(Ct);
            var maximum = await read.Values.AsNoTracking().Select(value => value.Amount).MaxAsync(Ct);
            var distinctSum = await read.Values.AsNoTracking().Select(value => value.Amount).Distinct().SumAsync(Ct);

            Assert.Equal([2m, 2m, 123456789012345.1234m], ordered);
            Assert.Equal([123456789012345.1234m], greaterThanThree);
            Assert.Equal(123456789012345.1235m, exactSum);
            Assert.Equal(123456789012345.1233m, arithmetic.Difference);
            Assert.Equal(123456789012345.1234m * 1.0001m, arithmetic.Product);
            Assert.Equal(123456789012345.1234m / 3m, arithmetic.Quotient);
            Assert.Equal(0.1234m, arithmetic.Remainder);
            Assert.Equal(-123456789012345.1234m, arithmetic.Negated);
            Assert.Equal(123456789012349.1234m, sum);
            Assert.Equal(123456789012349.1234m / 3m, average);
            Assert.Equal(2m, minimum);
            Assert.Equal(123456789012345.1234m, maximum);
            Assert.Equal(123456789012347.1234m, distinctSum);
            await read.Database.EnsureDeletedAsync(Ct);
        }
    }

    [Fact]
    public async Task Client_generated_guid_key_exists_before_save_and_survives_reload()
    {
        var ct = Ct;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(ct);
        await using var context = new GuidKeyContext(new DbContextOptionsBuilder<GuidKeyContext>().UseAdoNetSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync(ct);
        var row = new GuidKeyRow();
        context.Add(row);
        var key = row.Id;
        Assert.NotEqual(Guid.Empty, key);
        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();
        Assert.Equal(key, (await context.Rows.SingleAsync(ct)).Id);
    }

    [Fact]
    public async Task Explicit_default_key_mixed_with_generated_identity_fails_on_save()
    {
        var ct = Ct;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(ct);
        await using var context = new BlogContext(new DbContextOptionsBuilder<BlogContext>().UseAdoNetSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync(ct);
        context.AddRange(new Blog { Id = 0, Name = "default" }, new Blog { Id = 1, Name = "explicit" });

        await Assert.ThrowsAnyAsync<DbUpdateException>(() => context.SaveChangesAsync(ct));
    }

    [Fact]
    public async Task A_temporary_integer_key_made_permanent_is_inserted_explicitly()
    {
        var ct = Ct;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(ct);
        await using var context = new TemporaryKeyContext(new DbContextOptionsBuilder<TemporaryKeyContext>().UseAdoNetSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync(ct);
        var row = new TemporaryKeyRow();
        context.Add(row);
        var entry = context.Entry(row);
        entry.Property(value => value.Id).CurrentValue = 4242;
        entry.Property(value => value.Id).IsTemporary = false;
        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        Assert.Equal(4242, (await context.Rows.SingleAsync(ct)).Id);
    }

    private sealed class GuidKeyRow { public Guid Id { get; set; } }
    private sealed class GuidKeyContext(DbContextOptions<GuidKeyContext> options) : DbContext(options)
    {
        public DbSet<GuidKeyRow> Rows => Set<GuidKeyRow>();
    }

    private sealed class TemporaryKeyRow { public int Id { get; set; } }
    private sealed class TemporaryKeyContext(DbContextOptions<TemporaryKeyContext> options) : DbContext(options)
    {
        public DbSet<TemporaryKeyRow> Rows => Set<TemporaryKeyRow>();
    }

    [Fact]
    public async Task Database_defaults_apply_when_values_are_unset_and_read_only_defaults_round_trip()
    {
        var ct = Ct;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(ct);
        await using var context = new DefaultsContext(new DbContextOptionsBuilder<DefaultsContext>().UseAdoNetSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync(ct);
        var unset = new DefaultsRow { Id = 1 };
        var explicitValue = new DefaultsRow { Id = 2, Label = "chosen" };
        context.AddRange(unset, explicitValue);
        await context.SaveChangesAsync(ct);

        Assert.Equal("default-label", unset.Label);
        Assert.Equal("chosen", explicitValue.Label);
        Assert.Equal("fixed", unset.ReadOnly);
        Assert.Equal("fixed", explicitValue.ReadOnly);

        unset.Label = "updated";
        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();
        var reloaded = await context.Rows.OrderBy(row => row.Id).ToArrayAsync(ct);
        Assert.Equal(["updated", "chosen"], reloaded.Select(row => row.Label));
        Assert.All(reloaded, row => Assert.Equal("fixed", row.ReadOnly));
    }

    [Fact]
    public async Task Explicit_value_for_a_read_only_before_save_property_throws()
    {
        var ct = Ct;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(ct);
        await using var context = new ExplicitReadOnlyValueContext(new DbContextOptionsBuilder<ExplicitReadOnlyValueContext>().UseAdoNetSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync(ct);
        context.Add(new ExplicitReadOnlyValueRow { Id = 1, ReadOnly = "explicit" });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync(ct));
        Assert.Contains("ReadOnly", error.Message);
    }

    private sealed class DefaultsRow
    {
        public int Id { get; set; }
        public string? Label { get; set; }
        public string ReadOnly { get; set; } = "fixed";
    }

    private sealed class ExplicitReadOnlyValueRow
    {
        public int Id { get; set; }
        public string ReadOnly { get; set; } = "fixed";
    }

    private sealed class ExplicitReadOnlyValueContext(DbContextOptions<ExplicitReadOnlyValueContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<ExplicitReadOnlyValueRow>().Property(row => row.ReadOnly)
                .HasDefaultValue("fixed").ValueGeneratedOnAdd().Metadata
                .SetBeforeSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Throw);
    }

    private sealed class DefaultsContext(DbContextOptions<DefaultsContext> options) : DbContext(options)
    {
        public DbSet<DefaultsRow> Rows => Set<DefaultsRow>();
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<DefaultsRow>().Property(row => row.Label).HasDefaultValue("default-label");
            modelBuilder.Entity<DefaultsRow>().Property(row => row.ReadOnly).HasDefaultValue("fixed").ValueGeneratedOnAdd();
        }
    }

    [Fact]
    public async Task A_cancelled_single_predicate_query_throws_operation_canceled()
    {
        using var cancellation = new CancellationTokenSource();
        await using var context = new BlogContext(new DbContextOptionsBuilder<BlogContext>()
            .UseAdoNetSqlite("Data Source=:memory:").AddInterceptors(new CancelCommandInterceptor(cancellation)).Options);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await context.Blogs.SingleAsync(blog => blog.Name == "missing", cancellation.Token));
    }

    private sealed class CancelCommandInterceptor(CancellationTokenSource cancellation) : DbCommandInterceptor
    {
        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            cancellation.Cancel();
            return result;
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            cancellation.Cancel();
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task Decimal_aggregate_arithmetic_and_converted_type_ordering_follow_sqlite_capabilities()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(Ct);
        await using var context = new ConvertedOperatorsContext(new DbContextOptionsBuilder<ConvertedOperatorsContext>().UseAdoNetSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync(Ct);
        context.Rows.AddRange(
            new ConvertedOperatorRow { Decimal = 1.25m, At = new DateTime(2024, 1, 1), Duration = TimeSpan.FromMinutes(2), Count = 2 },
            new ConvertedOperatorRow { Decimal = 2.75m, At = new DateTime(2024, 1, 2), Duration = TimeSpan.FromMinutes(4), Count = 4 });
        await context.SaveChangesAsync(Ct);

        var sum = await context.Rows.SumAsync(row => row.Decimal, Ct);
        var average = await context.Rows.AverageAsync(row => row.Decimal, Ct);
        var minimum = await context.Rows.MinAsync(row => row.Decimal, Ct);
        var maximum = await context.Rows.MaxAsync(row => row.Decimal, Ct);
        var projections = await context.Rows.OrderBy(row => row.Id).Select(row => new
        {
            Sum = row.Decimal + 1m,
            Difference = row.At - new DateTime(2024, 1, 1),
            Duration = row.Duration,
            Count = row.Count + 3,
            Greater = row.Decimal > 2m,
            GreaterOrEqual = row.Decimal >= 2.75m,
            Less = row.Decimal < 2m,
            LessOrEqual = row.Count <= 4,
            Product = row.Decimal * 2m,
            Quotient = row.Decimal / 2m,
            Remainder = row.Decimal % 1m,
            Negated = -row.Decimal
        }).ToArrayAsync(Ct);

        Assert.Equal(4m, sum);
        Assert.Equal(2m, average);
        Assert.Equal(1.25m, minimum);
        Assert.Equal(2.75m, maximum);
        Assert.Equal(2.25m, projections[0].Sum);
        Assert.Equal(TimeSpan.Zero, projections[0].Difference);
        Assert.Equal(TimeSpan.FromMinutes(2), projections[0].Duration);
        Assert.Equal(5UL, projections[0].Count);
        Assert.False(projections[0].Greater);
        Assert.Equal(2.5m, projections[0].Product);
        Assert.Equal(0.625m, projections[0].Quotient);
        Assert.Equal(0.25m, projections[0].Remainder);
        Assert.Equal(-1.25m, projections[0].Negated);
        Assert.True(projections[1].Greater);
        Assert.True(projections[1].GreaterOrEqual);
        Assert.False(projections[1].Less);
        Assert.True(projections[1].LessOrEqual);
    }

    private sealed class ConvertedOperatorRow
    {
        public int Id { get; set; }
        public decimal Decimal { get; set; }
        public DateTime At { get; set; }
        public TimeSpan Duration { get; set; }
        public ulong Count { get; set; }
    }

    private sealed class ConvertedOperatorsContext(DbContextOptions<ConvertedOperatorsContext> options) : DbContext(options)
    {
        public DbSet<ConvertedOperatorRow> Rows => Set<ConvertedOperatorRow>();
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ConvertedOperatorRow>(entity =>
            {
                entity.Property(row => row.Decimal).HasPrecision(18, 4);
                entity.Property(row => row.At).HasConversion<string>();
                entity.Property(row => row.Duration).HasConversion<string>();
                entity.Property(row => row.Count).HasConversion<string>();
            });
        }
    }

    private sealed class PrecisionDecimalContext : DbContext
    {
        public PrecisionDecimalContext(string connectionString)
            : base(new DbContextOptionsBuilder<PrecisionDecimalContext>().UseAdoNetSqlite(connectionString).Options) { }

        public PrecisionDecimalContext(SqliteConnection connection)
            : base(new DbContextOptionsBuilder<PrecisionDecimalContext>().UseAdoNetSqlite(connection).Options) { }

        public PrecisionDecimalContext(SqliteConnection connection, IAdoNetDialect dialect)
            : base(new DbContextOptionsBuilder<PrecisionDecimalContext>()
                .UseAdoNetSqlite(connection, adoNetOptionsAction: options => options.UseDialect(dialect)).Options) { }

        public DbSet<PrecisionDecimalValue> Values => Set<PrecisionDecimalValue>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<PrecisionDecimalValue>().Property(value => value.Amount).HasPrecision(18, 4);
    }

    private sealed class PrecisionDecimalValue
    {
        public int Id { get; set; }

        public decimal Amount { get; set; }
    }
}

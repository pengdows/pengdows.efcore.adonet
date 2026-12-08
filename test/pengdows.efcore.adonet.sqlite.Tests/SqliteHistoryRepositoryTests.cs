using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Data.Sqlite;

namespace pengdows.efcore.adonet.sqlite.Tests;

public sealed class SqliteHistoryRepositoryTests
{
    private static IHistoryRepository Repository()
    {
        var context = new HistoryContext(new DbContextOptionsBuilder<HistoryContext>()
            .UseAdoNetSqlite("Data Source=:memory:")
            .Options);
        return context.GetService<IHistoryRepository>();
    }

    [Fact]
    public void Create_script_has_the_sqlite_migration_history_table_shape()
        => Assert.Equal(
            "CREATE TABLE \"__EFMigrationsHistory\" (\n    \"MigrationId\" TEXT NOT NULL CONSTRAINT \"PK___EFMigrationsHistory\" PRIMARY KEY,\n    \"ProductVersion\" TEXT NOT NULL\n);\n",
            Repository().GetCreateScript().ReplaceLineEndings("\n"));

    [Fact]
    public void Create_if_missing_script_uses_create_table_if_not_exists()
        => Assert.Contains("CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\"", Repository().GetCreateIfNotExistsScript());

    [Fact]
    public void Delete_script_targets_the_migration_id()
        => Assert.Contains("DELETE FROM \"__EFMigrationsHistory\"\nWHERE \"MigrationId\" = 'Migration1';", Repository().GetDeleteScript("Migration1").ReplaceLineEndings("\n"));

    [Fact]
    public void Insert_script_writes_migration_id_and_product_version()
        => Assert.Contains(
            "INSERT INTO \"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\")\nVALUES ('Migration1', '10.0.0');",
            Repository().GetInsertScript(new HistoryRow("Migration1", "10.0.0")).ReplaceLineEndings("\n"));

    [Fact]
    public void Begin_if_exists_script_is_not_supported()
        => Assert.Throws<NotSupportedException>(() => Repository().GetBeginIfExistsScript("Migration1"));

    [Fact]
    public void Begin_if_not_exists_script_is_not_supported()
        => Assert.Throws<NotSupportedException>(() => Repository().GetBeginIfNotExistsScript("Migration1"));

    [Fact]
    public void End_if_script_is_not_supported()
        => Assert.Throws<NotSupportedException>(() => Repository().GetEndIfScript());

    private sealed class HistoryContext(DbContextOptions<HistoryContext> options) : DbContext(options);
}

public sealed class SqliteConnectionTimeoutTests
{
    [Fact]
    public void Connection_string_command_timeout_sets_sqlite_default_timeout()
    {
        using var context = new TimeoutContext(new DbContextOptionsBuilder<TimeoutContext>()
            .UseAdoNetSqlite("Data Source=:memory:", options => options.CommandTimeout(42))
            .Options);

        Assert.Equal(42, Assert.IsType<SqliteConnection>(context.Database.GetDbConnection()).DefaultTimeout);
    }

    [Fact]
    public void Supplied_connection_command_timeout_updates_the_existing_connection()
    {
        using var connection = new SqliteConnection("Data Source=:memory:") { DefaultTimeout = 21 };
        using var context = new TimeoutContext(new DbContextOptionsBuilder<TimeoutContext>()
            .UseAdoNetSqlite(connection, adoNetOptionsAction: options => options.CommandTimeout(42))
            .Options);

        Assert.Same(connection, context.Database.GetDbConnection());
        Assert.Equal(42, connection.DefaultTimeout);
    }

    private sealed class TimeoutContext(DbContextOptions<TimeoutContext> options) : DbContext(options);
}

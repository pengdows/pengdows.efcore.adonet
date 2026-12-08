using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Data.Sqlite;

namespace pengdows.efcore.adonet.sqlite.Tests;

public sealed class SqliteDatabaseCreatorParityTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Exists_is_false_when_the_database_file_is_missing(bool async)
    {
        var path = NewFile();
        using var context = new EmptyContext(Options(path));
        var creator = context.GetService<IRelationalDatabaseCreator>();

        Assert.False(async ? await creator.ExistsAsync(Ct) : creator.Exists());
        Assert.False(async ? await context.Database.CanConnectAsync(Ct) : context.Database.CanConnect());
        Assert.False(File.Exists(path));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Exists_is_true_for_an_existing_database(bool async)
    {
        var path = NewFile();
        await using (var connection = new SqliteConnection($"Data Source={path}"))
        {
            if (async)
            {
                await connection.OpenAsync(Ct);
            }
            else
            {
                connection.Open();
            }
        }

        using var context = new EmptyContext(Options(path));
        var creator = context.GetService<IRelationalDatabaseCreator>();

        Assert.True(async ? await creator.ExistsAsync(Ct) : creator.Exists());
        Assert.True(async ? await context.Database.CanConnectAsync(Ct) : context.Database.CanConnect());
        File.Delete(path);
    }

    [Fact]
    public void Exists_is_true_for_an_in_memory_database()
    {
        using var context = new EmptyContext(new DbContextOptionsBuilder<EmptyContext>()
            .UseAdoNetSqlite("Data Source=:memory:").Options);

        Assert.True(context.GetService<IRelationalDatabaseCreator>().Exists());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Deleting_an_in_memory_database_clears_its_schema(bool async)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(Ct);
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Data (Value TEXT); INSERT INTO Data VALUES ('present');";
            await command.ExecuteNonQueryAsync(Ct);
        }

        using var context = new EmptyContext(new DbContextOptionsBuilder<EmptyContext>().UseAdoNetSqlite(connection).Options);
        Assert.True(async ? await context.Database.EnsureDeletedAsync(Ct) : context.Database.EnsureDeleted());

        await using var verify = connection.CreateCommand();
        verify.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Data';";
        Assert.Equal(0L, await verify.ExecuteScalarAsync(Ct));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Has_tables_is_false_for_an_empty_database(bool async)
    {
        var path = NewFile();
        using (var connection = new SqliteConnection($"Data Source={path}"))
        {
            if (async)
            {
                await connection.OpenAsync(Ct);
            }
            else
            {
                connection.Open();
            }
        }

        using var context = new EmptyContext(Options(path));
        var creator = context.GetService<IRelationalDatabaseCreator>();

        Assert.False(async ? await creator.HasTablesAsync(Ct) : creator.HasTables());
        File.Delete(path);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Has_tables_is_true_when_a_table_exists(bool async)
    {
        var path = NewFile();
        await using (var connection = new SqliteConnection($"Data Source={path}"))
        {
            if (async)
            {
                await connection.OpenAsync(Ct);
            }
            else
            {
                connection.Open();
            }

            await using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE Dummy (Foo INTEGER)";
            if (async)
            {
                await command.ExecuteNonQueryAsync(Ct);
            }
            else
            {
                command.ExecuteNonQuery();
            }
        }

        using var context = new EmptyContext(Options(path));
        var creator = context.GetService<IRelationalDatabaseCreator>();

        Assert.True(async ? await creator.HasTablesAsync(Ct) : creator.HasTables());
        File.Delete(path);
    }

    private static string NewFile()
        => Path.Combine(Path.GetTempPath(), $"adonet-sqlite-{Guid.NewGuid():N}.db");

    private static DbContextOptions<EmptyContext> Options(string path)
        => new DbContextOptionsBuilder<EmptyContext>().UseAdoNetSqlite($"Data Source={path}").Options;

    private sealed class EmptyContext(DbContextOptions<EmptyContext> options) : DbContext(options);
}

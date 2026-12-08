using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace pengdows.efcore.adonet.sqlserver.Tests;

public sealed class SqlServerIdempotentMigrationScriptTests
{
    [Fact]
    public void Migration_scripts_use_tsql_transaction_syntax()
        => Assert.Equal("BEGIN TRANSACTION;", SqlServerDialect.Instance.Sql.StartTransactionStatement);

    [Fact]
    public void History_repository_generates_tsql_conditionals_and_escapes_migration_ids()
    {
        using var context = new DbContext(new DbContextOptionsBuilder()
            .UseAdoNetSqlServer("Server=.;Database=x")
            .Options);
        var history = context.GetService<IHistoryRepository>();

        Assert.Contains("IF NOT EXISTS", history.GetBeginIfNotExistsScript("2026'001_Migration"));
        Assert.Contains("[__EFMigrationsHistory]", history.GetBeginIfNotExistsScript("2026'001_Migration"));
        Assert.Contains("N'2026''001_Migration'", history.GetBeginIfNotExistsScript("2026'001_Migration"));
        Assert.Contains("IF EXISTS", history.GetBeginIfExistsScript("2026001_Migration"));
        Assert.Contains("END", history.GetEndIfScript());
        var createScript = history.GetCreateIfNotExistsScript();
        Assert.Contains("IF OBJECT_ID", createScript);
        Assert.DoesNotContain("CREATE TABLE IF NOT EXISTS", createScript);
    }
}

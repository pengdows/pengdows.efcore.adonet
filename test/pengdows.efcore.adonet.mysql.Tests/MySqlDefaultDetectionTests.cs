using Microsoft.EntityFrameworkCore;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.mysql.Tests;

/// <summary>
///     The connection-string overload detects the server when it is configured, so the database named in the string may not exist
///     yet: the context is what creates it. Detection reads the server, not the database.
/// </summary>
public class MySqlDefaultDetectionTests(MySqlFixture fixture) : IClassFixture<MySqlFixture>
{
    private static CancellationToken Ct
        => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_default_overload_configures_before_the_database_exists_so_the_context_can_create_it()
    {
        var database = "detect_" + Guid.NewGuid().ToString("N")[..12];
        var options = new DbContextOptionsBuilder<RoundContext>().AllowManyDialects()
            .UseAdoNetMySql(fixture.ConnectionStringFor(database))
            .Options;

        await using var context = new RoundContext(options);
        try
        {
            await context.Database.EnsureCreatedAsync(Ct);
            Assert.True(await context.Database.CanConnectAsync(Ct));
        }
        finally
        {
            await context.Database.EnsureDeletedAsync(Ct);
        }
    }
}

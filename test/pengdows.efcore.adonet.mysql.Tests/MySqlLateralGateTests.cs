using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.mysql.Tests;

/// <summary>
///     A correlated Take inside SelectMany needs LATERAL (MySQL 8.0.14 and later). With the dialect detected from the server
///     (<see cref="MySqlDialect.AutoDetectAsync(DbProviderFactory, string)" />), a server without it refuses the query at translation
///     rather than sending LATERAL. Run on 5.7 with <c>PENGDOWS_MYSQL_TEST_IMAGE=mysql:5.7</c>.
/// </summary>
public class MySqlLateralGateTests(MySqlFixture fixture) : IClassFixture<MySqlFixture>
{
    private static CancellationToken Ct
        => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_correlated_take_is_refused_at_translation_on_a_server_without_lateral_and_runs_on_one_with_it()
    {
        await fixture.CreateTablesOnceAsync<RoundContext>(o => new RoundContext(o));
        var dialect = await MySqlDialect.AutoDetectAsync(MySqlConnectorFactory.Instance, fixture.ConnectionString, Ct);

        var builder = new DbContextOptionsBuilder<RoundContext>().AllowManyDialects()
            .UseAdoNetMySql(fixture.ConnectionString, o => o.UseDialect(dialect));
        await using var context = new RoundContext(builder.Options);
        await context.Items.ExecuteDeleteAsync(Ct);
        context.Items.Add(new RoundItem { Id = 1, Amount = 1m, Ratio = 1 });
        await context.SaveChangesAsync(Ct);

        var query = context.Items.SelectMany(i => context.Items.Where(j => j.Id == i.Id).OrderBy(j => j.Id).Take(1), (i, j) => j.Id);

        if (dialect.Sql.LateralJoins is null)
        {
            await Assert.ThrowsAnyAsync<InvalidOperationException>(() => query.ToListAsync(Ct));
            return;
        }

        Assert.Equal([1], await query.ToListAsync(Ct));
    }

    [Fact]
    public async Task The_default_overload_detects_the_server_and_refuses_a_correlated_take_it_cannot_run()
    {
        await fixture.CreateTablesOnceAsync<RoundContext>(o => new RoundContext(o));
        var expected = await MySqlDialect.AutoDetectAsync(MySqlConnectorFactory.Instance, fixture.ConnectionString, Ct);

        // No UseDialect: the connection-string overload detects the server version itself.
        var builder = new DbContextOptionsBuilder<RoundContext>().AllowManyDialects()
            .UseAdoNetMySql(fixture.ConnectionString);
        await using var context = new RoundContext(builder.Options);
        await context.Items.ExecuteDeleteAsync(Ct);
        context.Items.Add(new RoundItem { Id = 1, Amount = 1m, Ratio = 1 });
        await context.SaveChangesAsync(Ct);

        var query = context.Items.SelectMany(i => context.Items.Where(j => j.Id == i.Id).OrderBy(j => j.Id).Take(1), (i, j) => j.Id);

        if (expected.Sql.LateralJoins is null)
        {
            await Assert.ThrowsAnyAsync<InvalidOperationException>(() => query.ToListAsync(Ct));
            return;
        }

        Assert.Equal([1], await query.ToListAsync(Ct));
    }
}

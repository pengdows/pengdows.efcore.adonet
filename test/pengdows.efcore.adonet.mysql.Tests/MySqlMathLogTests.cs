using Microsoft.EntityFrameworkCore;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.mysql.Tests;

/// <summary>
///     A decimal cast to double, as <c>Math.Log((double)x, 2)</c> writes it, on a real server against the in-memory result. MySQL
///     5.7 rejects <c>CAST(x AS DOUBLE)</c> (the form arrived in 8.0.17), so the cast must not depend on it. The suite runs on 5.7
///     with <c>PENGDOWS_MYSQL_TEST_IMAGE=mysql:5.7</c>.
/// </summary>
public class MySqlMathLogTests(MySqlFixture fixture) : IClassFixture<MySqlFixture>
{
    private static CancellationToken Ct
        => TestContext.Current.CancellationToken;

    private static readonly decimal[] Amounts = [1m, 2m, 8m, 0.5m, 1000m];

    [Fact]
    public async Task Log_of_a_decimal_cast_to_double_with_a_base_matches_in_memory()
    {
        await fixture.CreateTablesOnceAsync<RoundContext>(o => new RoundContext(o));
        await using var context = fixture.CreateContext<RoundContext>(o => new RoundContext(o));
        await context.Items.ExecuteDeleteAsync(Ct);
        context.Items.AddRange(Amounts.Select((a, i) => new RoundItem { Id = i + 1, Amount = a }));
        await context.SaveChangesAsync(Ct);

        var expected = Amounts.Select(a => Math.Round(Math.Log((double)a, 2), 9)).ToList();
        var translated = (await context.Items.OrderBy(i => i.Id).Select(i => Math.Round(Math.Log((double)i.Amount, 2), 9)).ToListAsync(Ct)).ToList();

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task Natural_log_of_a_decimal_cast_to_double_matches_in_memory()
    {
        await fixture.CreateTablesOnceAsync<RoundContext>(o => new RoundContext(o));
        await using var context = fixture.CreateContext<RoundContext>(o => new RoundContext(o));
        await context.Items.ExecuteDeleteAsync(Ct);
        context.Items.AddRange(Amounts.Select((a, i) => new RoundItem { Id = i + 1, Amount = a }));
        await context.SaveChangesAsync(Ct);

        var expected = Amounts.Select(a => Math.Round(Math.Log((double)a), 9)).ToList();
        var translated = (await context.Items.OrderBy(i => i.Id).Select(i => Math.Round(Math.Log((double)i.Amount), 9)).ToListAsync(Ct)).ToList();

        Assert.Equal(expected, translated);
    }
}

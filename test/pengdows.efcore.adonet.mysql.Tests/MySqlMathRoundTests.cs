using Microsoft.EntityFrameworkCore;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.mysql.Tests;

public sealed class RoundItem
{
    public int Id { get; set; }

    public decimal Amount { get; set; }

    public double Ratio { get; set; }
}

public sealed class RoundContext(DbContextOptions<RoundContext> options) : DbContext(options)
{
    public DbSet<RoundItem> Items => Set<RoundItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<RoundItem>(entity => entity.ToTable("RoundItems"));
}

/// <summary>
///     <c>Math.Round(x)</c> defaults to <see cref="MidpointRounding.ToEven" />, so a midpoint goes to the even neighbour (2.5 is 2,
///     3.5 is 4). MySQL's ROUND goes away from zero (2.5 is 3). Checked on a real server against the in-memory result.
/// </summary>
public class MySqlMathRoundTests(MySqlFixture fixture) : IClassFixture<MySqlFixture>
{
    private static CancellationToken Ct
        => TestContext.Current.CancellationToken;

    private static readonly decimal[] Amounts = [2.5m, 3.5m, -2.5m, -3.5m, 7.25m, 0.5m, 1.5m, -0.5m, 10m];

    private static readonly double[] Ratios = [2.5, 3.5, -2.5, -3.5, 7.25, 0.5, 1.5, -0.5, 10];

    [Fact]
    public async Task Math_round_of_a_decimal_midpoint_goes_to_the_even_neighbour_as_in_memory()
    {
        await fixture.CreateTablesOnceAsync<RoundContext>(o => new RoundContext(o));
        await using var context = fixture.CreateContext<RoundContext>(o => new RoundContext(o));
        await context.Items.ExecuteDeleteAsync(Ct);
        context.Items.AddRange(Amounts.Select((a, i) => new RoundItem { Id = i + 1, Amount = a }));
        await context.SaveChangesAsync(Ct);

        var expected = Amounts.Select(a => Math.Round(a)).ToList();
        var translated = await context.Items.OrderBy(i => i.Id).Select(i => Math.Round(i.Amount)).ToListAsync(Ct);

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task Math_round_of_a_double_midpoint_goes_to_the_even_neighbour_as_in_memory()
    {
        await fixture.CreateTablesOnceAsync<RoundContext>(o => new RoundContext(o));
        await using var context = fixture.CreateContext<RoundContext>(o => new RoundContext(o));
        await context.Items.ExecuteDeleteAsync(Ct);
        context.Items.AddRange(Ratios.Select((r, i) => new RoundItem { Id = i + 1, Ratio = r }));
        await context.SaveChangesAsync(Ct);

        var expected = Ratios.Select(r => Math.Round(r)).ToList();
        var translated = await context.Items.OrderBy(i => i.Id).Select(i => Math.Round(i.Ratio)).ToListAsync(Ct);

        Assert.Equal(expected, translated);
    }
}

using Microsoft.EntityFrameworkCore;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.mysql.Tests;

public sealed class RemoveItem
{
    public int Id { get; set; }

    public string Label { get; set; } = "";
}

public sealed class RemoveContext(DbContextOptions<RemoveContext> options) : DbContext(options)
{
    public DbSet<RemoveItem> Items => Set<RemoveItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<RemoveItem>(entity => entity.ToTable("RemoveItems"));
}

/// <summary>
///     <c>string.Remove</c> in a filter and in a projection, on a real server, against the in-memory result. Remove(start) keeps the
///     first <c>start</c> characters; Remove(start, count) also drops <c>count</c> characters after them.
/// </summary>
public class MySqlStringRemoveTests(MySqlFixture fixture) : IClassFixture<MySqlFixture>
{
    private static CancellationToken Ct
        => TestContext.Current.CancellationToken;

    // Every label is at least start + count long, so .NET's Remove does not throw for any of them.
    private static readonly string[] Labels = ["alphabet", "beta", "gamma", "bet", "delta"];

    private async Task<RemoveContext> SeededAsync()
    {
        await fixture.CreateTablesOnceAsync<RemoveContext>(o => new RemoveContext(o));
        var context = fixture.CreateContext<RemoveContext>(o => new RemoveContext(o));
        await context.Items.ExecuteDeleteAsync(Ct);
        context.Items.AddRange(Labels.Select((l, i) => new RemoveItem { Id = i + 1, Label = l }));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    [Fact]
    public async Task Remove_from_a_start_in_a_filter_matches_the_in_memory_result()
    {
        await using var context = await SeededAsync();

        var expected = Labels.Select((l, i) => (Id: i + 1, Label: l)).Where(x => x.Label.Remove(1) == "a").Select(x => x.Id).ToList();
        var translated = await context.Items.Where(i => i.Label.Remove(1) == "a").OrderBy(i => i.Id).Select(i => i.Id).ToListAsync(Ct);

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task Remove_from_a_start_and_count_in_a_projection_matches_the_in_memory_result()
    {
        await using var context = await SeededAsync();

        var expected = Labels.Select(l => l.Remove(1, 2)).ToList();
        var translated = (await context.Items.AsNoTracking().OrderBy(i => i.Id).Select(i => i.Label.Remove(1, 2)).ToListAsync(Ct)).ToList();

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task Remove_from_a_start_and_count_in_a_filter_matches_the_in_memory_result()
    {
        await using var context = await SeededAsync();

        var expected = Labels.Count(l => l.Remove(1, 2) == "gma");
        var translated = await context.Items.CountAsync(i => i.Label.Remove(1, 2) == "gma", Ct);

        Assert.Equal(expected, translated);
    }
}

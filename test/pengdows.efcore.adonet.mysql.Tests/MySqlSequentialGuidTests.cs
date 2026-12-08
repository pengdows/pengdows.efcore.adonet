using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.mysql.Tests;

public sealed class GuidKeyedItem
{
    public Guid Id { get; set; }

    public string Label { get; set; } = "";
}

public sealed class SequentialGuidContext(DbContextOptions<SequentialGuidContext> options) : DbContext(options)
{
    public DbSet<GuidKeyedItem> Items => Set<GuidKeyedItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<GuidKeyedItem>(entity =>
        {
            entity.ToTable("SeqGuidItems");
            entity.Property(x => x.Label).HasMaxLength(50);
        });
}

public sealed class DefaultedGuidContext(DbContextOptions<DefaultedGuidContext> options) : DbContext(options)
{
    public DbSet<GuidKeyedItem> Items => Set<GuidKeyedItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<GuidKeyedItem>(entity =>
        {
            entity.ToTable("SeqGuidItems");
            entity.Property(x => x.Id).HasDefaultValueSql("UUID()");
        });
}

/// <summary>
///     A Guid key with no SQL default is generated on the client as a time-ordered RFC 4122 version 4 GUID, so that inserts
///     cluster in a MySQL index. The layout is checked on the generator and the selection on the model, not by the database.
/// </summary>
public class MySqlSequentialGuidGeneratorTests
{
    private static CancellationToken Ct
        => TestContext.Current.CancellationToken;

    [Fact]
    public void Generated_guids_are_version_4_with_the_rfc_4122_variant()
    {
        var generator = new MySqlSequentialGuidValueGenerator();

        var text = generator.Next(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero)).ToString();

        Assert.Equal('4', text[14]);
        Assert.Contains(text[19], "89ab");
    }

    [Fact]
    public void A_later_instant_sorts_later_as_text()
    {
        var generator = new MySqlSequentialGuidValueGenerator();
        var earlier = generator.Next(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero)).ToString();
        var later = generator.Next(new DateTimeOffset(2026, 6, 1, 12, 0, 1, TimeSpan.Zero)).ToString();

        Assert.True(string.CompareOrdinal(earlier, later) < 0, $"{earlier} should sort before {later}");
    }

    [Fact]
    public void Values_generated_at_the_same_instant_are_distinct()
    {
        var generator = new MySqlSequentialGuidValueGenerator();
        var instant = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        var values = Enumerable.Range(0, 1000).Select(_ => generator.Next(instant)).ToHashSet();

        Assert.Equal(1000, values.Count);
    }

    [Fact]
    public void A_guid_key_with_no_default_sql_is_generated_by_the_sequential_generator()
    {
        var db = new FakeMySql();
        using var context = db.Context<SequentialGuidContext>(options => new SequentialGuidContext(options));
        var entityType = context.Model.FindEntityType(typeof(GuidKeyedItem))!;
        var property = entityType.FindProperty(nameof(GuidKeyedItem.Id))!;

        var selected = context.GetService<IValueGeneratorSelector>().TrySelect(property, entityType, out var generator);

        Assert.True(selected);
        Assert.IsType<MySqlSequentialGuidValueGenerator>(generator);
        Assert.False(generator!.GeneratesTemporaryValues);
    }

    [Fact]
    public void A_guid_with_a_default_sql_is_left_to_the_database()
    {
        var db = new FakeMySql();
        using var context = db.Context<DefaultedGuidContext>(options => new DefaultedGuidContext(options));
        var entityType = context.Model.FindEntityType(typeof(GuidKeyedItem))!;
        var property = entityType.FindProperty(nameof(GuidKeyedItem.Id))!;

        var selected = context.GetService<IValueGeneratorSelector>().TrySelect(property, entityType, out var generator);

        Assert.False(selected && generator is MySqlSequentialGuidValueGenerator);
    }
}

/// <summary>Against a real server: keys written in sequence sort, as text, in the order they were written.</summary>
public class MySqlSequentialGuidExecutionTests(MySqlFixture fixture) : IClassFixture<MySqlFixture>
{
    private static CancellationToken Ct
        => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Keys_inserted_in_sequence_read_back_in_insertion_order_when_sorted_as_text()
    {
        await fixture.CreateTablesOnceAsync<SequentialGuidContext>(options => new SequentialGuidContext(options));
        await using (var clear = fixture.CreateContext<SequentialGuidContext>(options => new SequentialGuidContext(options)))
        {
            await clear.Database.ExecuteSqlRawAsync("DELETE FROM `SeqGuidItems`", Ct);
        }

        var written = new List<Guid>();
        for (var i = 0; i < 20; i++)
        {
            await using var context = fixture.CreateContext<SequentialGuidContext>(options => new SequentialGuidContext(options));
            var item = new GuidKeyedItem { Label = $"item {i}" };
            context.Items.Add(item);
            await context.SaveChangesAsync(Ct);
            written.Add(item.Id);
            await Task.Delay(3, Ct);
        }

        await using var verify = fixture.CreateContext<SequentialGuidContext>(options => new SequentialGuidContext(options));
        var readBack = await verify.Items.OrderBy(x => x.Id).Select(x => x.Id).ToListAsync(Ct);

        Assert.Equal(written.Count, readBack.Count);
        Assert.Equal(written, readBack);
    }
}

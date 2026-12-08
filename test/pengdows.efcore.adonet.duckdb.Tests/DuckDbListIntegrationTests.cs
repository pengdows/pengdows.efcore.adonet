using Microsoft.EntityFrameworkCore;

namespace pengdows.efcore.adonet.duckdb.Tests;

public sealed class DuckDbListIntegrationTests(DuckDbFixture fixture) : IClassFixture<DuckDbFixture>
{
    [Fact]
    public async Task Native_list_round_trips_queries_and_detects_in_place_mutation()
    {
        const string tableName = "NativeListRoundTrip";
        var cancellationToken = TestContext.Current.CancellationToken;
        await using (var setup = fixture.CreateContext<ListContext>(options => new ListContext(options)))
        {
            await setup.Database.ExecuteSqlRawAsync($"DROP TABLE IF EXISTS \"{tableName}\"", cancellationToken);
            var script = setup.Database.GenerateCreateScript();
            Assert.Contains("INTEGER[]", script, StringComparison.OrdinalIgnoreCase);
            await setup.Database.ExecuteSqlRawAsync(script, cancellationToken);
        }

        await using (var write = fixture.CreateContext<ListContext>(options => new ListContext(options)))
        {
            write.Rows.AddRange(
                new ListRow { Id = 1, Values = [int.MinValue, 3, 42, int.MaxValue] },
                new ListRow { Id = 2, Values = [] },
                new ListRow { Id = 3, Values = null });
            await write.SaveChangesAsync(cancellationToken);
        }

        await using (var query = fixture.CreateContext<ListContext>(options => new ListContext(options)))
        {
            var expected = new[] { int.MinValue, 3, 42, int.MaxValue };
            var values = await query.Rows.AsNoTracking().Where(row => row.Id == 1).Select(row => row.Values).SingleAsync(cancellationToken);
            Assert.Equal(expected, values);
            Assert.Equal(1, await query.Rows.CountAsync(row => row.Values!.Contains(42), cancellationToken));
            Assert.Equal(4, await query.Rows.Where(row => row.Id == 1).Select(row => row.Values!.Count).SingleAsync(cancellationToken));
            Assert.Equal(42, await query.Rows.Where(row => row.Id == 1).Select(row => row.Values![2]).SingleAsync(cancellationToken));
            Assert.Empty(await query.Rows.Where(row => row.Id == 2).Select(row => row.Values!).SingleAsync(cancellationToken));
            Assert.Null(await query.Rows.Where(row => row.Id == 3).Select(row => row.Values).SingleAsync(cancellationToken));

            var tracked = await query.Rows.SingleAsync(row => row.Id == 1, cancellationToken);
            tracked.Values![1] = -9;
            await query.SaveChangesAsync(cancellationToken);
        }

        await using (var verify = fixture.CreateContext<ListContext>(options => new ListContext(options)))
        {
            Assert.Equal(
                new[] { int.MinValue, -9, 42, int.MaxValue },
                await verify.Rows.AsNoTracking().Where(row => row.Id == 1).Select(row => row.Values).SingleAsync(cancellationToken));
        }
    }

    private sealed class ListRow
    {
        public int Id { get; set; }
        public List<int>? Values { get; set; }
    }

    private sealed class ListContext(DbContextOptions<ListContext> options) : DbContext(options)
    {
        public DbSet<ListRow> Rows => Set<ListRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var row = modelBuilder.Entity<ListRow>();
            row.ToTable("NativeListRoundTrip");
            row.HasKey(value => value.Id);
            row.Property(value => value.Id).ValueGeneratedNever();
            row.Property(value => value.Values).HasColumnType("INTEGER[]");
        }
    }
}

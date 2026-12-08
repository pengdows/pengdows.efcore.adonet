using Microsoft.EntityFrameworkCore;

namespace pengdows.efcore.adonet.duckdb.Tests;

public sealed class DuckDbStructScalarFieldTests(DuckDbFixture fixture) : IClassFixture<DuckDbFixture>
{
    [Fact]
    public void Scalar_struct_fields_drive_native_ddl_and_queries()
    {
        var fake = new FakeDuckDb();
        using var context = fake.Context<ScalarStructContext>(options => new ScalarStructContext(options));

        var createScript = context.Database.GenerateCreateScript();
        var query = context.Rows.Where(row => row.Code == "A1").Select(row => row.Level).ToQueryString();

        Assert.Contains("STRUCT(", createScript, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("metadata", createScript, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("profile", createScript, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("metadata", query, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("profile", query, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("sku", query, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("level", query, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Scalar_struct_fields_round_trip_filter_and_update_in_duckdb()
    {
        const string tableName = "ScalarStructFields";
        var cancellationToken = TestContext.Current.CancellationToken;
        await using (var setup = fixture.CreateContext<ScalarStructContext>(options => new ScalarStructContext(options)))
        {
            await setup.Database.ExecuteSqlRawAsync($"DROP TABLE IF EXISTS \"{tableName}\"", cancellationToken);
            var script = setup.Database.GenerateCreateScript();
            await setup.Database.ExecuteSqlRawAsync(script, cancellationToken);
        }

        await using (var write = fixture.CreateContext<ScalarStructContext>(options => new ScalarStructContext(options)))
        {
            write.Rows.Add(new ScalarStructRow { Id = 1, Code = "A1", Level = 7 });
            await write.SaveChangesAsync(cancellationToken);
        }

        await using (var context = fixture.CreateContext<ScalarStructContext>(options => new ScalarStructContext(options)))
        {
            var loaded = await context.Rows.AsNoTracking().SingleAsync(row => row.Code == "A1", cancellationToken);
            Assert.Equal("A1", loaded.Code);
            Assert.Equal(7, loaded.Level);

            var tracked = await context.Rows.SingleAsync(row => row.Id == 1, cancellationToken);
            tracked.Level = 11;
            await context.SaveChangesAsync(cancellationToken);
        }

        await using (var verify = fixture.CreateContext<ScalarStructContext>(options => new ScalarStructContext(options)))
        {
            Assert.Equal(11, await verify.Rows.Where(row => row.Code == "A1").Select(row => row.Level).SingleAsync(cancellationToken));
            await verify.Database.ExecuteSqlRawAsync($"DROP TABLE \"{tableName}\"", cancellationToken);
        }
    }

    private sealed class ScalarStructRow
    {
        public int Id { get; set; }
        public string Code { get; set; } = "";
        public int Level { get; set; }
    }

    private sealed class ScalarStructContext(DbContextOptions<ScalarStructContext> options) : DbContext(options)
    {
        public DbSet<ScalarStructRow> Rows => Set<ScalarStructRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var row = modelBuilder.Entity<ScalarStructRow>();
            row.ToTable("ScalarStructFields");
            row.HasKey(value => value.Id);
            row.Property(value => value.Id).ValueGeneratedNever();
            row.Property(value => value.Code).HasStructField("metadata", "profile").HasStructFieldName("sku");
            row.Property(value => value.Level).HasStructField("metadata", "profile");
        }
    }
}

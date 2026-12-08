using Microsoft.EntityFrameworkCore;

namespace pengdows.efcore.adonet.sqlite.Tests;

public sealed class SqlitePrimitiveCollectionParityTests
{
    [Fact]
    public void Empty_json_text_for_a_primitive_collection_throws_when_materialized()
    {
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var context = new PrimitiveContext(new DbContextOptionsBuilder<PrimitiveContext>()
            .UseAdoNetSqlite(connection)
            .Options);
        context.Database.EnsureCreated();
        context.Database.ExecuteSqlRaw("INSERT INTO PrimitiveRows (Id, \"Values\") VALUES (1, '')");

        Assert.Throws<InvalidOperationException>(() => context.Rows.Single());
    }

    private sealed class PrimitiveRow
    {
        public int Id { get; set; }
        public List<string> Values { get; set; } = [];
    }

    private sealed class PrimitiveContext(DbContextOptions<PrimitiveContext> options) : DbContext(options)
    {
        public DbSet<PrimitiveRow> Rows => Set<PrimitiveRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<PrimitiveRow>().ToTable("PrimitiveRows");
    }
}

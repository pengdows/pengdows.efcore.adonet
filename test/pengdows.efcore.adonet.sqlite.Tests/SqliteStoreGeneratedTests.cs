using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace pengdows.efcore.adonet.sqlite.Tests;

public sealed class SqliteStoreGeneratedTests
{
    [Fact]
    public async Task A_non_rowid_generated_binary_key_uses_the_store_default()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken);
        await using var context = new StoreGeneratedContext(new DbContextOptionsBuilder<StoreGeneratedContext>().UseAdoNetSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync(cancellationToken);

        var row = new GeneratedBinaryKeyRow();
        context.Add(row);
        await context.SaveChangesAsync(cancellationToken);

        Assert.Equal(16, row.Id.Length);
        context.ChangeTracker.Clear();
        var persisted = await context.Rows.SingleAsync(cancellationToken);
        Assert.Equal(16, persisted.Id.Length);
        Assert.Equal(row.Id, persisted.Id);
    }

    private sealed class GeneratedBinaryKeyRow
    {
        public byte[] Id { get; set; } = null!;
    }

    private sealed class StoreGeneratedContext(DbContextOptions<StoreGeneratedContext> options) : DbContext(options)
    {
        public DbSet<GeneratedBinaryKeyRow> Rows => Set<GeneratedBinaryKeyRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<GeneratedBinaryKeyRow>().Property(row => row.Id)
                .ValueGeneratedOnAdd().HasDefaultValueSql("randomblob(16)");
    }
}

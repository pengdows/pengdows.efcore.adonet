using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace pengdows.efcore.adonet.mysql.Tests;

/// <summary>
///     A real SingleStore server (no Testcontainers.SingleStore package exists, so this builds the container directly):
///     confirms AutoDetect reads its handshake (a MySQL-compatible version, by design) and its @@version_comment (the one
///     signal that actually names it) the way the fakeDb cases assume.
/// </summary>
public sealed class SingleStoreAutoDetectTests : IAsyncLifetime
{
    private const string Password = "SingleStore123!";
    private IContainer? _container;

    public async ValueTask InitializeAsync()
    {
        _container = new ContainerBuilder("singlestore/cluster-in-a-box:latest")
            .WithEnvironment("ROOT_PASSWORD", Password)
            .WithEnvironment("START_AFTER_INIT", "Y")
            .WithPortBinding(3306, true)
            .Build();
        await _container.StartAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_container != null)
        {
            await _container.DisposeAsync();
        }
    }

    private string ConnectionString
        => new MySqlConnectionStringBuilder
        {
            Server = _container!.Hostname,
            Port = _container.GetMappedPublicPort(3306),
            UserID = "root",
            Password = Password,
            AllowPublicKeyRetrieval = true,
            ConnectionTimeout = 2
        }.ConnectionString;

    // The container reports its port open before the server inside has finished bootstrapping and will accept
    // connections (observed directly: ~30-40 seconds after the port opens); retry instead of trusting the port alone.
    private async Task<MySqlDialect> AutoDetectWithRetryAsync(CancellationToken cancellationToken)
    {
        Exception? last = null;
        for (var attempt = 0; attempt < 30; attempt++)
        {
            try
            {
                return await MySqlDialect.AutoDetectAsync(MySqlConnectorFactory.Instance, ConnectionString, cancellationToken);
            }
            catch (Exception exception)
            {
                last = exception;
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            }
        }

        throw new InvalidOperationException("SingleStore never became ready to accept connections.", last);
    }

    [Fact]
    public async Task A_real_SingleStore_server_is_detected_as_SingleStore()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var dialect = await AutoDetectWithRetryAsync(cancellationToken);
        Assert.Same(MySqlDialect.SingleStore, dialect);

        var database = $"pengdows_{Guid.NewGuid():N}";
        await using (var admin = new MySqlConnection(ConnectionString))
        {
            await admin.OpenAsync(cancellationToken);
            await using var create = admin.CreateCommand();
            create.CommandText = $"CREATE DATABASE `{database}`";
            await create.ExecuteNonQueryAsync(cancellationToken);
        }

        try
        {
            var connectionString = new MySqlConnectionStringBuilder(ConnectionString) { Database = database }.ConnectionString;
            var options = new DbContextOptionsBuilder<SingleStoreProbeContext>()
                .AllowManyDialects()
                .UseAdoNetMySql(connectionString, provider => provider.UseDialect(dialect))
                .Options;
            await using var context = new SingleStoreProbeContext(options);
            await context.Database.EnsureCreatedAsync(cancellationToken);

            context.Rows.Add(new SingleStoreProbe { Value = "before-雪-𐐷", Notes = new string('x', 1000) });
            await context.SaveChangesAsync(cancellationToken);
            var row = await context.Rows.SingleAsync(cancellationToken);
            Assert.True(row.Id > 0);
            Assert.Equal("seed", row.Status);
            Assert.Equal(1000, row.Notes.Length);
            row.Value = "after-雪-𐐷";
            await context.SaveChangesAsync(cancellationToken);

            var persisted = await context.Rows.AsNoTracking().SingleAsync(cancellationToken);
            Assert.Equal("after-雪-𐐷", persisted.Value);
            Assert.Equal(new string('x', 1000), persisted.Notes);
        }
        finally
        {
            await using var admin = new MySqlConnection(ConnectionString);
            await admin.OpenAsync(cancellationToken);
            await using var drop = admin.CreateCommand();
            drop.CommandText = $"DROP DATABASE IF EXISTS `{database}`";
            await drop.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private sealed class SingleStoreProbeContext(DbContextOptions<SingleStoreProbeContext> options) : DbContext(options)
    {
        public DbSet<SingleStoreProbe> Rows => Set<SingleStoreProbe>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<SingleStoreProbe>(entity =>
            {
                entity.ToTable("Probe");
                entity.HasKey(row => row.Id);
                entity.Property(row => row.Id).UseMySqlIdentityColumn();
                entity.Property(row => row.Value).IsRequired();
                entity.Property(row => row.Status).HasDefaultValue("seed");
                entity.Property(row => row.Notes).HasColumnType("longtext").IsRequired();
            });
        }
    }

    private sealed class SingleStoreProbe
    {
        public int Id { get; set; }
        public string Value { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
    }
}

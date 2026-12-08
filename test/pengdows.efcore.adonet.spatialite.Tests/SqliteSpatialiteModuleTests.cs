using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using pengdows.efcore.adonet.NetTopologySuite;
using pengdows.efcore.adonet.sqlite;

namespace pengdows.efcore.adonet.spatialite.Tests;

/// <summary>
///     The SQLite plugin's spatial option loads mod_spatialite on each connection it opens. This runs that same load on a real
///     connection and asks a SpatiaLite function for an answer, so a missing or broken module fails here rather than in a spatial
///     test that runs against it.
/// </summary>
public class SqliteSpatialiteModuleTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Ef_persists_reads_and_queries_spatial_data_with_spatialite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        var options = new DbContextOptionsBuilder<SpatialContext>()
            .UseAdoNetSqlite(connection, contextOwnsConnection: false, adoNetOptionsAction: o => o.UseNetTopologySuite())
            .Options;
        await using var context = new SpatialContext(options);
        await context.Database.OpenConnectionAsync(Ct);
        await context.Database.EnsureCreatedAsync(Ct);

        var point = new SpatialPlace { Location = new Point(1, 2) { SRID = 4326 } };
        context.Places.Add(point);
        await context.SaveChangesAsync(Ct);

        var loaded = await context.Places.AsNoTracking().SingleAsync(Ct);
        var distance = await context.Places.Select(row => row.Location.Distance(new Point(4, 6) { SRID = 4326 })).SingleAsync(Ct);
        var intersects = await context.Places.Select(row => row.Location.Intersects(new Point(1, 2) { SRID = 4326 })).SingleAsync(Ct);

        Assert.Equal((1d, 2d, 4326), (loaded.Location.X, loaded.Location.Y, loaded.Location.SRID));
        Assert.Equal(5d, distance, precision: 8);
        Assert.True(intersects);
    }

    [Fact]
    public void mod_spatialite_loads_and_its_spatial_functions_answer()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.EnableExtensions(true);

        connection.LoadExtension("mod_spatialite");

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT ST_AsText(ST_GeomFromText('POINT(1 2)'))";
        Assert.Equal("POINT(1 2)", command.ExecuteScalar());
    }

    private sealed class SpatialContext(DbContextOptions<SpatialContext> options) : DbContext(options)
    {
        public DbSet<SpatialPlace> Places => Set<SpatialPlace>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<SpatialPlace>().Property(place => place.Location).HasSrid(4326);
    }

    private sealed class SpatialPlace
    {
        public int Id { get; set; }
        public Point Location { get; set; } = null!;
    }
}

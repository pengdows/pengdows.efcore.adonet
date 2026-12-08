using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace pengdows.efcore.adonet.sqlite.Tests;

/// <summary>
///     The SRID is stored under the upstream annotation name (<c>Sqlite:Srid</c>, Microsoft's), and a model that still carries
///     this provider's earlier name (<c>AdoNet:Sqlite:Srid</c>) reads the same SRID, so existing snapshots keep working.
/// </summary>
public class SqliteSridAnnotationTests
{
    [Fact]
    public void Generic_and_non_generic_property_builders_set_srid()
    {
        var genericBuilder = new ModelBuilder();
        var generic = genericBuilder.Entity<Place>().Property(place => place.Location).HasSrid(4326);
        var nonGenericBuilder = new ModelBuilder();
        var nonGeneric = nonGenericBuilder.Entity<Place>().Property(nameof(Place.Location)).HasSrid(3857);

        Assert.Equal(4326, generic.Metadata.GetSrid());
        Assert.Equal(3857, nonGeneric.Metadata.GetSrid());
    }

    [Fact]
    public void Convention_property_builder_sets_srid()
    {
        var builder = new ModelBuilder();
        var property = builder.Entity<Place>().Property(place => place.Location).Metadata;
        var conventionBuilder = ((IConventionProperty)property).Builder;

        Assert.Equal(4326, conventionBuilder.HasSrid(4326, fromDataAnnotation: true)!.Metadata.GetSrid());
    }

    [Fact]
    public void Can_get_and_set_srid()
    {
        var property = new ModelBuilder().Entity<Place>().Property(place => place.Location).Metadata;

        Assert.Null(property.GetSrid());
        property.SetSrid(4326);
        Assert.Equal(4326, property.GetSrid());
        property.SetSrid(null);
        Assert.Null(property.GetSrid());
    }

    public sealed class Place
    {
        public int Id { get; set; }
        public string Location { get; set; } = "";
    }

    public sealed class LocationDetails
    {
        public string Location { get; set; } = "";
    }

    public sealed class ComplexPlace
    {
        public int Id { get; set; }
        public LocationDetails Details { get; set; } = new();
    }

    public sealed class ComplexSridContext(DbContextOptions<ComplexSridContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<ComplexPlace>().ComplexProperty(p => p.Details, details => details.Property(p => p.Location).HasSrid(4326));
    }

    public sealed class SridContext(DbContextOptions<SridContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Place>(b => b.Property(p => p.Location).HasSrid(4326));
    }

    public sealed class LegacySridContext(DbContextOptions<LegacySridContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Place>(b => b.Property(p => p.Location).HasAnnotation("AdoNet:Sqlite:Srid", 3857));
    }

    private static DbContextOptions<T> Options<T>() where T : DbContext
        => new DbContextOptionsBuilder<T>().ConfigureWarnings(w => w.Ignore(CoreEventId.ManyServiceProvidersCreatedWarning)).UseAdoNetSqlite("Data Source=:memory:").Options;

    [Fact]
    public void HasSrid_stores_the_upstream_annotation_name()
    {
        using var context = new SridContext(Options<SridContext>());

        var property = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(Place))!.FindProperty(nameof(Place.Location))!;

        Assert.Equal(4326, property.FindAnnotation("Sqlite:Srid")?.Value);
    }

    [Fact]
    public void A_legacy_annotation_name_still_reads_the_srid()
    {
        using var context = new LegacySridContext(Options<LegacySridContext>());

        Assert.Equal(3857, context.Model.FindEntityType(typeof(Place))!.FindProperty(nameof(Place.Location))!.GetSrid());
    }

    [Fact]
    public void Complex_type_property_builder_sets_the_sqlite_srid()
    {
        using var context = new ComplexSridContext(Options<ComplexSridContext>());
        var property = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(ComplexPlace))!.GetComplexProperties().Single().ComplexType.FindProperty(nameof(LocationDetails.Location))!;

        Assert.Equal(4326, property.GetSrid());
    }
}

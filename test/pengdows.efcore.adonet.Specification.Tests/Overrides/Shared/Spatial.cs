namespace pengdows.efcore.adonet.Specification.Tests;

public abstract partial class SpatialQueryAdoNetTest<THost>
    where THost : IDatabaseHost, new()
{
    public partial class AdoNetFixture
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
        {
            SpatialTestSupport.RequireSpatialSupport<THost>();
            base.OnModelCreating(modelBuilder, context);
        }
    }
}

public abstract partial class SpatialAdoNetTest<THost>
    where THost : IDatabaseHost, new()
{
    public partial class AdoNetFixture
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
        {
            SpatialTestSupport.RequireSpatialSupport<THost>();
            base.OnModelCreating(modelBuilder, context);
        }
    }
}

internal static class SpatialTestSupport
{
    public static void RequireSpatialSupport<THost>()
        where THost : IDatabaseHost, new()
    {
        var host = new THost();
        if (!host.UsesNetTopologySuite)
        {
            throw new CapabilitySkipException(
                $"[SKIP:{host.Dialect.Name}] Spatialite is run in its dedicated system-SQLite test lane.");
        }
    }
}

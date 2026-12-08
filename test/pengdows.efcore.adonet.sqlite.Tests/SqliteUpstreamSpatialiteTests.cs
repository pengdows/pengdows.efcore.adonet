using Microsoft.EntityFrameworkCore.Infrastructure;

namespace pengdows.efcore.adonet.sqlite.Tests;

/// <summary>
///     The public loader's null argument contracts. Native module loading is not exercised here because the host's installed
///     SpatiaLite package can hang during metadata initialization.
/// </summary>
public class SqliteUpstreamSpatialiteTests
{
    [Fact]
    public void TryLoad_rejects_null()
        => Assert.Throws<ArgumentNullException>(() => SpatialiteLoader.TryLoad(null!));

    [Fact]
    public void Load_rejects_null()
        => Assert.Throws<ArgumentNullException>(() => SpatialiteLoader.Load(null!));
}

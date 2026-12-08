using System.Diagnostics.CodeAnalysis;
using pengdows.efcore.adonet.NetTopologySuite;

namespace Microsoft.EntityFrameworkCore.Infrastructure;

/// <summary>SQLite's provider-specific entry point for enabling NetTopologySuite support.</summary>
public static class SqliteNetTopologySuiteOptionsBuilderExtensions
{
    [RequiresDynamicCode("NetTopologySuite's types aren't supported with NativeAOT.")]
    public static SqliteDbContextOptionsBuilder UseNetTopologySuite(this SqliteDbContextOptionsBuilder optionsBuilder)
    {
        AdoNetNetTopologySuiteExtensions.UseNetTopologySuite(optionsBuilder);
        return optionsBuilder;
    }
}

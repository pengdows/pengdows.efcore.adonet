using System.Diagnostics.CodeAnalysis;
using pengdows.efcore.adonet.NetTopologySuite;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>SQLite's NetTopologySuite service registration helper.</summary>
public static class SqliteNetTopologySuiteServiceCollectionExtensions
{
    [RequiresDynamicCode("NetTopologySuite's types aren't supported with NativeAOT.")]
    public static IServiceCollection AddEntityFrameworkSqliteNetTopologySuite(this IServiceCollection serviceCollection)
        => AdoNetNetTopologySuiteExtensions.AddEntityFrameworkAdoNetNetTopologySuite(serviceCollection);
}

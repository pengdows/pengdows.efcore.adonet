using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using pengdows.efcore.adonet.Infrastructure;

namespace pengdows.efcore.adonet.mysql;

/// <summary>
///     Pomelo's <c>AddMySql&lt;TContext&gt;</c> shape, so a registration moved from Pomelo changes only its
///     <c>using</c> and drops the server-version argument. The provider detects the version itself.
/// </summary>
public static class MySqlServiceCollectionExtensions
{
    /// <summary>Registers <typeparamref name="TContext" /> on the MySQL provider, with Pomelo's two option callbacks.</summary>
    public static IServiceCollection AddMySql<TContext>(
        this IServiceCollection serviceCollection,
        string connectionString,
        Action<AdoNetDbContextOptionsBuilder>? mySqlOptionsAction = null,
        Action<DbContextOptionsBuilder>? optionsAction = null)
        where TContext : DbContext
        => serviceCollection.AddDbContext<TContext>(o =>
        {
            o.UseAdoNetMySql(connectionString, mySqlOptionsAction);
            optionsAction?.Invoke(o);
        });
}

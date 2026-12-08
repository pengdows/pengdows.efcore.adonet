using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using pengdows.efcore.adonet.Infrastructure;

namespace pengdows.efcore.adonet.mysql.Tests;

/// <summary>
///     The connection-string overload detects the server's dialect by connecting. Tests that only build a context and
///     translate SQL, against a placeholder server, use this instead: MySqlDialect.Instance, no connection opened.
/// </summary>
public static class MySqlNoServerOptions
{
    public static DbContextOptionsBuilder UseAdoNetMySqlWithoutDetection(
        this DbContextOptionsBuilder optionsBuilder,
        string connectionString,
        Action<AdoNetDbContextOptionsBuilder>? adoNetOptionsAction = null)
        => optionsBuilder.UseAdoNet(
            MySqlConnectorFactory.Instance,
            connectionString,
            MySqlDialect.Instance,
            AdoNetProviderOptions.Configure(MySqlDialect.Instance, adoNetOptionsAction));

    public static DbContextOptionsBuilder<TContext> UseAdoNetMySqlWithoutDetection<TContext>(
        this DbContextOptionsBuilder<TContext> optionsBuilder,
        string connectionString,
        Action<AdoNetDbContextOptionsBuilder>? adoNetOptionsAction = null)
        where TContext : DbContext
        => (DbContextOptionsBuilder<TContext>)((DbContextOptionsBuilder)optionsBuilder).UseAdoNetMySqlWithoutDetection(connectionString, adoNetOptionsAction);
}

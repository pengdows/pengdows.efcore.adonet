using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using pengdows.efcore.adonet.Infrastructure;

namespace pengdows.efcore.adonet.mysql;

/// <summary>
///     MySQL through MySqlConnectorFactory, with the MySqlDialect: from a connection string, a connection, a data source, or a connection string
///     or connection set later through <c>Database</c>. <c>adoNetOptionsAction</c> runs after the dialect is set.
/// </summary>
public static class MySqlDbContextOptionsBuilderExtensions
{
    /// <summary>Configures default CLR-to-MySQL store type mappings.</summary>
    public static AdoNetDbContextOptionsBuilder DefaultDataTypeMappings(
        this AdoNetDbContextOptionsBuilder optionsBuilder,
        Func<MySqlDefaultDataTypeMappings, MySqlDefaultDataTypeMappings> configure)
        => optionsBuilder.UseDialect(dialect => RequireMySql(dialect).WithDefaultDataTypeMappings(configure));

    /// <summary>Configures handling of schema names in the EF model.</summary>
    public static AdoNetDbContextOptionsBuilder SchemaBehavior(
        this AdoNetDbContextOptionsBuilder optionsBuilder,
        MySqlSchemaBehavior behavior,
        Func<string, string, string>? translator = null)
        => optionsBuilder.UseDialect(dialect => RequireMySql(dialect).WithSchemaBehavior(behavior, translator));

    /// <summary>Enables translations for string methods that take a <see cref="StringComparison"/> argument.</summary>
    public static AdoNetDbContextOptionsBuilder EnableStringComparisonTranslations(
        this AdoNetDbContextOptionsBuilder optionsBuilder,
        bool enable = true)
        => optionsBuilder.UseDialect(dialect => RequireMySql(dialect).WithStringComparisonTranslations(enable));

    /// <summary>Sets an automatic key/index string limit of 767 or 3072 bytes; null disables the convention.</summary>
    public static AdoNetDbContextOptionsBuilder LimitKeyedOrIndexedStringColumnLength(
        this AdoNetDbContextOptionsBuilder optionsBuilder,
        int? maxKeyBytes = 3072)
        => optionsBuilder.UseDialect(dialect => RequireMySql(dialect).WithKeyLengthLimit(maxKeyBytes));

    private static MySqlDialect RequireMySql(IAdoNetDialect dialect)
        => dialect as MySqlDialect
            ?? throw new InvalidOperationException($"MySQL options cannot be applied to dialect '{dialect.Name}'.");

    /// <summary>
    ///     Detects the server's version and dialect (<see cref="MySqlDialect.AutoDetect(DbProviderFactory, string)" />) when the options
    ///     are configured, so features the server lacks are refused at translation. It opens one connection per server and keeps
    ///     the result for the life of the process; a failed detection is not kept, and its exception reaches the caller.
    /// </summary>
    public static DbContextOptionsBuilder UseAdoNetMySql(
        this DbContextOptionsBuilder optionsBuilder,
        string connectionString,
        Action<AdoNetDbContextOptionsBuilder>? adoNetOptionsAction = null)
    {
        var dialect = DetectedDialect(connectionString);
        return optionsBuilder.UseAdoNet(
            MySqlConnectorFactory.Instance,
            connectionString,
            dialect,
            AdoNetProviderOptions.Configure(dialect, adoNetOptionsAction));
    }

    private static readonly ConcurrentDictionary<string, MySqlDialect> DetectedDialects = new(StringComparer.Ordinal);

    // Detection needs the server, not the database: the context may be what creates the database named in the string.
    private static MySqlDialect DetectedDialect(string connectionString)
    {
        var builder = new MySqlConnectionStringBuilder(connectionString) { Database = string.Empty };
        return DetectedDialects.GetOrAdd(builder.ConnectionString, cs => MySqlDialect.AutoDetect(MySqlConnectorFactory.Instance, cs));
    }

    /// <summary>
    ///     The same MySqlDialect dialect over any driver: <paramref name="providerFactory" /> supplies the connections, so a
    ///     driver is swapped at this entry point (the default driver is the one the other overloads use).
    /// </summary>
    public static DbContextOptionsBuilder UseAdoNetMySql(
        this DbContextOptionsBuilder optionsBuilder,
        DbProviderFactory providerFactory,
        string connectionString,
        Action<AdoNetDbContextOptionsBuilder>? adoNetOptionsAction = null)
        => optionsBuilder.UseAdoNet(
            providerFactory,
            connectionString,
            MySqlDialect.Instance,
            AdoNetProviderOptions.Configure(MySqlDialect.Instance, adoNetOptionsAction));

    /// <summary>Over <paramref name="connection" />, which the caller owns unless <paramref name="contextOwnsConnection" />.</summary>
    public static DbContextOptionsBuilder UseAdoNetMySql(
        this DbContextOptionsBuilder optionsBuilder,
        DbConnection connection,
        bool contextOwnsConnection = false,
        Action<AdoNetDbContextOptionsBuilder>? adoNetOptionsAction = null)
        => optionsBuilder.UseAdoNet(connection, contextOwnsConnection, AdoNetProviderOptions.Configure(MySqlDialect.Instance, adoNetOptionsAction));

    /// <summary>Connections from <paramref name="dataSource" />, which the caller owns.</summary>
    public static DbContextOptionsBuilder UseAdoNetMySql(
        this DbContextOptionsBuilder optionsBuilder,
        DbDataSource dataSource,
        Action<AdoNetDbContextOptionsBuilder>? adoNetOptionsAction = null)
        => optionsBuilder.UseAdoNet(
            dataSource,
            MySqlDialect.Instance,
            AdoNetProviderOptions.Configure(MySqlDialect.Instance, adoNetOptionsAction));

    /// <summary>The connection string, or connection, is set later through <c>Database</c>.</summary>
    public static DbContextOptionsBuilder UseAdoNetMySql(
        this DbContextOptionsBuilder optionsBuilder,
        Action<AdoNetDbContextOptionsBuilder>? adoNetOptionsAction = null)
        => optionsBuilder.UseAdoNet(MySqlConnectorFactory.Instance, AdoNetProviderOptions.Configure(MySqlDialect.Instance, adoNetOptionsAction));

    public static DbContextOptionsBuilder<TContext> UseAdoNetMySql<TContext>(
        this DbContextOptionsBuilder<TContext> optionsBuilder,
        string connectionString,
        Action<AdoNetDbContextOptionsBuilder>? adoNetOptionsAction = null)
        where TContext : DbContext
        => (DbContextOptionsBuilder<TContext>)((DbContextOptionsBuilder)optionsBuilder).UseAdoNetMySql(connectionString, adoNetOptionsAction);

    public static DbContextOptionsBuilder<TContext> UseAdoNetMySql<TContext>(
        this DbContextOptionsBuilder<TContext> optionsBuilder,
        DbConnection connection,
        bool contextOwnsConnection = false,
        Action<AdoNetDbContextOptionsBuilder>? adoNetOptionsAction = null)
        where TContext : DbContext
        => (DbContextOptionsBuilder<TContext>)((DbContextOptionsBuilder)optionsBuilder).UseAdoNetMySql(
            connection, contextOwnsConnection, adoNetOptionsAction);

    public static DbContextOptionsBuilder<TContext> UseAdoNetMySql<TContext>(
        this DbContextOptionsBuilder<TContext> optionsBuilder,
        DbDataSource dataSource,
        Action<AdoNetDbContextOptionsBuilder>? adoNetOptionsAction = null)
        where TContext : DbContext
        => (DbContextOptionsBuilder<TContext>)((DbContextOptionsBuilder)optionsBuilder).UseAdoNetMySql(dataSource, adoNetOptionsAction);

    public static DbContextOptionsBuilder<TContext> UseAdoNetMySql<TContext>(
        this DbContextOptionsBuilder<TContext> optionsBuilder,
        Action<AdoNetDbContextOptionsBuilder>? adoNetOptionsAction = null)
        where TContext : DbContext
        => (DbContextOptionsBuilder<TContext>)((DbContextOptionsBuilder)optionsBuilder).UseAdoNetMySql(adoNetOptionsAction);

    /// <summary>Makes <c>UseAdoNet(MySqlConnectorFactory.Instance, ...)</c> pick this dialect without <c>UseDialect</c>.</summary>
    public static void RegisterDialect()
        => AdoNetDialects.Register<MySqlConnectorFactory>(MySqlDialect.Instance);

    public static DbContextOptionsBuilder<TContext> UseAdoNetMySql<TContext>(
        this DbContextOptionsBuilder<TContext> optionsBuilder,
        DbProviderFactory providerFactory,
        string connectionString,
        Action<AdoNetDbContextOptionsBuilder>? adoNetOptionsAction = null)
        where TContext : DbContext
        => (DbContextOptionsBuilder<TContext>)((DbContextOptionsBuilder)optionsBuilder).UseAdoNetMySql(
            providerFactory, connectionString, adoNetOptionsAction);
}

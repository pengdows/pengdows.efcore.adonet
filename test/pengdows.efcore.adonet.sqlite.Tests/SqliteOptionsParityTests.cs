using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using pengdows.efcore.adonet.Infrastructure;

namespace pengdows.efcore.adonet.sqlite.Tests;

public sealed class SqliteOptionsParityTests
{
    [Fact]
    public void Options_extension_preserves_connection_settings_and_ownership()
    {
        var configured = new DbContextOptionsBuilder()
            .UseAdoNetSqlite("Data Source=first.db", options => options.MaxBatchSize(17).CommandTimeout(9))
            .Options.FindExtension<AdoNetOptionsExtension>()!;

        Assert.Equal("Data Source=first.db", configured.ConnectionString);
        Assert.Equal(17, configured.MaxBatchSize);
        Assert.Equal(9, configured.CommandTimeout);

        var noConnection = new DbContextOptionsBuilder()
            .UseAdoNetSqlite(options => options.MaxBatchSize(13))
            .Options.FindExtension<AdoNetOptionsExtension>()!;
        Assert.Null(noConnection.ConnectionString);
        Assert.Null(noConnection.Connection);
        Assert.Equal(13, noConnection.MaxBatchSize);

        using var connection = new SqliteConnection("Data Source=:memory:");
        var owned = new DbContextOptionsBuilder()
            .UseAdoNetSqlite(connection, contextOwnsConnection: true)
            .Options.FindExtension<AdoNetOptionsExtension>()!;
        Assert.Same(connection, owned.Connection);
        Assert.True(owned.IsConnectionOwned);

        var replacedByConnection = new DbContextOptionsBuilder()
            .UseAdoNetSqlite("Data Source=first.db")
            .UseAdoNetSqlite(connection)
            .Options.FindExtension<AdoNetOptionsExtension>()!;
        Assert.Same(connection, replacedByConnection.Connection);
        Assert.Null(replacedByConnection.ConnectionString);

        var replacedByString = new DbContextOptionsBuilder()
            .UseAdoNetSqlite(connection, contextOwnsConnection: true)
            .UseAdoNetSqlite("Data Source=second.db")
            .Options.FindExtension<AdoNetOptionsExtension>()!;
        Assert.Null(replacedByString.Connection);
        Assert.Equal("Data Source=second.db", replacedByString.ConnectionString);
        Assert.False(replacedByString.IsConnectionOwned);
    }

    [Fact]
    public void Generic_options_keep_the_configured_connection_form()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var withConnection = new DbContextOptionsBuilder<OptionsContext>().UseAdoNetSqlite(connection).Options
            .FindExtension<AdoNetOptionsExtension>()!;
        Assert.Same(connection, withConnection.Connection);
        Assert.False(withConnection.IsConnectionOwned);

        var withConnectionString = new DbContextOptionsBuilder<OptionsContext>().UseAdoNetSqlite("Data Source=generic.db").Options
            .FindExtension<AdoNetOptionsExtension>()!;
        Assert.Equal("Data Source=generic.db", withConnectionString.ConnectionString);
        Assert.Null(withConnectionString.Connection);
    }

    [Fact]
    public void Database_facade_rejects_a_negative_command_timeout()
    {
        using var context = new OptionsContext(new DbContextOptionsBuilder<OptionsContext>().UseAdoNetSqlite("Data Source=:memory:").Options);

        Assert.Throws<ArgumentException>(() => context.Database.SetCommandTimeout(-1));
    }

    [Fact]
    public void Migration_builder_provider_detection_matches_sqlite_identity()
    {
        Assert.True(new MigrationBuilder(SqliteDialect.Instance.Name).IsSqlite());
        Assert.False(new MigrationBuilder("Microsoft.EntityFrameworkCore.InMemory").IsSqlite());
    }

    [Fact]
    public void Service_registration_applies_sqlite_and_relational_options()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection()
            .AddSqlite<OptionsContext>("Data Source=services.db", options => options.CommandTimeout(8), options => options.EnableDetailedErrors());
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<OptionsContext>();
        var extension = context.GetService<IDbContextOptions>().FindExtension<AdoNetOptionsExtension>()!;

        Assert.Equal("Data Source=services.db", extension.ConnectionString);
        Assert.Equal(8, extension.CommandTimeout);
        Assert.True(context.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()!.DetailedErrorsEnabled);
    }

    private sealed class OptionsContext(DbContextOptions<OptionsContext> options) : DbContext(options);
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.mysql.Tests;

/// <summary>
///     Pomelo's <c>AddMySql&lt;TContext&gt;</c> shape: a context registered in one call, on the MySQL provider, with the
///     same two option callbacks. The server version Pomelo takes as an argument is not needed here; the provider detects it.
/// </summary>
public class MySqlPomeloShapeTests(MySqlFixture fixture) : IClassFixture<MySqlFixture>
{
    public sealed class ShapeContext(DbContextOptions<ShapeContext> options) : DbContext(options)
    {
    }

    [Fact]
    public void AddMySql_registers_a_context_on_the_mysql_provider()
    {
        var services = new ServiceCollection();

        services.AddMySql<ShapeContext>(fixture.ConnectionString, optionsAction: o => o.AllowManyDialects());

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        Assert.True(scope.ServiceProvider.GetRequiredService<ShapeContext>().Database.IsMySql());
    }

    [Fact]
    public void AddMySql_passes_both_option_callbacks_through()
    {
        var services = new ServiceCollection();
        var mysqlOptionsCalled = false;
        var optionsCalled = false;

        services.AddMySql<ShapeContext>(
            fixture.ConnectionString,
            _ => mysqlOptionsCalled = true,
            o =>
            {
                optionsCalled = true;
                o.AllowManyDialects();
            });

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        _ = scope.ServiceProvider.GetRequiredService<ShapeContext>();

        Assert.True(mysqlOptionsCalled);
        Assert.True(optionsCalled);
    }
}

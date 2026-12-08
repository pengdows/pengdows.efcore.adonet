using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.Extensions.DependencyInjection;
using pengdows.efcore.adonet.Design;
using pengdows.efcore.adonet.Infrastructure;

namespace pengdows.efcore.adonet.sqlite.Tests;

public sealed class SqliteDesignTimeCodeGeneratorTests
{
    [Fact]
    public void Generates_the_sqlite_provider_call_with_only_the_connection_string()
    {
        var result = CreateGenerator().GenerateUseProvider("Data Source=Test", providerOptions: null);

        Assert.Equal("UseAdoNetSqlite", result.Method);
        Assert.Collection(result.Arguments, argument => Assert.Equal("Data Source=Test", argument));
        Assert.Null(result.ChainedCall);
    }

    [Fact]
    public void Generates_sqlite_provider_options_inside_the_provider_closure()
    {
        var providerOptions = new MethodCallCodeFragment(typeof(SqliteDesignTimeCodeGeneratorTests).GetMethod(nameof(SetOption))!);

        var result = CreateGenerator().GenerateUseProvider("Data Source=Test", providerOptions);

        Assert.Equal("UseAdoNetSqlite", result.Method);
        Assert.Collection(
            result.Arguments,
            argument => Assert.Equal("Data Source=Test", argument),
            argument =>
            {
                var closure = Assert.IsType<NestedClosureCodeFragment>(argument);
                Assert.Equal("x", closure.Parameter);
                Assert.Same(providerOptions, Assert.Single(closure.MethodCalls));
            });
        Assert.Null(result.ChainedCall);
    }

    [Fact]
    public void Generates_the_spatial_plugin_call_inside_the_provider_closure()
    {
        var services = new ServiceCollection();
        new SqliteDesignTimeServices().ConfigureDesignTimeServices(services);
        var generator = services.BuildServiceProvider().GetRequiredService<IProviderConfigurationCodeGenerator>();

        var result = generator.GenerateUseProvider("Data Source=Test", new MethodCallCodeFragment("UseNetTopologySuite"));

        Assert.Equal("UseAdoNetSqlite", result.Method);
        Assert.Collection(
            result.Arguments,
            argument => Assert.Equal("Data Source=Test", argument),
            argument =>
            {
                var closure = Assert.IsType<NestedClosureCodeFragment>(argument);
                Assert.Equal("x", closure.Parameter);
                Assert.Equal("UseNetTopologySuite", Assert.Single(closure.MethodCalls).Method);
            });
        Assert.Null(result.ChainedCall);
    }

    private static AdoNetProviderCodeGenerator CreateGenerator()
        => new(
#pragma warning disable EF1001 // ProviderCodeGeneratorDependencies is required to exercise EF's code generator contract.
            new ProviderCodeGeneratorDependencies([]),
#pragma warning restore EF1001
            AdoNetProviderCodeGenerator.UseMethod(typeof(pengdows.efcore.adonet.sqlite.SqliteDbContextOptionsBuilderExtensions), nameof(pengdows.efcore.adonet.sqlite.SqliteDbContextOptionsBuilderExtensions.UseAdoNetSqlite)));

    public static AdoNetDbContextOptionsBuilder SetOption(DbContextOptionsBuilder builder) => throw new NotSupportedException();
}

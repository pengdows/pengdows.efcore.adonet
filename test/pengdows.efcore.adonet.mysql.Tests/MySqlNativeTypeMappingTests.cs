using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.mysql.Tests;

public sealed class MySqlNativeTypeMappingTests
{
    [Theory]
    [InlineData(typeof(bool), "BIT(1)")]
    [InlineData(typeof(DateTime), "DATETIME")]
    [InlineData(typeof(DateTimeOffset), "TIMESTAMP(6)")]
    [InlineData(typeof(TimeSpan), "TIME")]
    public void Dialect_can_configure_default_clr_store_types(Type clrType, string expected)
    {
        var dialect = MySqlDialect.Instance.WithDefaultDataTypeMappings(m => m
            .WithClrBoolean(MySqlBooleanType.Bit1)
            .WithClrDateTime(MySqlDateTimeType.DateTime)
            .WithClrDateTimeOffset(MySqlDateTimeType.Timestamp6)
            .WithClrTimeSpan(MySqlTimeSpanType.Time));

        Assert.Equal(expected, dialect.TypeMappings.GetStoreType(clrType));
    }

    [Fact]
    public void Time_only_default_precision_is_validated_and_applied()
    {
        var dialect = MySqlDialect.Instance.WithDefaultDataTypeMappings(m => m.WithClrTimeOnly(3));

        Assert.Equal("TIME(3)", dialect.TypeMappings.GetStoreType(typeof(TimeOnly)));
        Assert.Throws<ArgumentOutOfRangeException>(() => MySqlDialect.Instance.WithDefaultDataTypeMappings(m => m.WithClrTimeOnly(7)));
    }

    [Fact]
    public void Configured_dialect_mapping_is_used_by_the_ef_type_mapping_source()
    {
        using var context = new BlogContext(
            new DbContextOptionsBuilder<BlogContext>()
                .AllowManyDialects()
                .UseAdoNetMySqlWithoutDetection("Server=localhost", options => options.DefaultDataTypeMappings(m => m.WithClrDateTime(MySqlDateTimeType.Timestamp)))
                .Options);

        var mapping = context.GetService<IRelationalTypeMappingSource>().FindMapping(typeof(DateTime));

        Assert.NotNull(mapping);
        Assert.Equal("TIMESTAMP", mapping!.StoreType);
    }

    [Theory]
    [InlineData(MySqlBooleanType.Bit1, "BIT(1)")]
    [InlineData(MySqlBooleanType.TinyInt1, "TINYINT(1)")]
    public void Configured_boolean_store_type_resolves_back_to_bool(MySqlBooleanType type, string storeType)
    {
        using var context = new BlogContext(
            new DbContextOptionsBuilder<BlogContext>()
                .AllowManyDialects()
                .UseAdoNetMySqlWithoutDetection("Server=localhost", options => options.DefaultDataTypeMappings(m => m.WithClrBoolean(type)))
                .Options);

        var mapping = context.GetService<IRelationalTypeMappingSource>().FindMapping(storeType);

        Assert.NotNull(mapping);
        Assert.Equal(typeof(bool), mapping!.ClrType);
    }

    [Fact]
    public void Default_boolean_mapping_uses_tinyint_one()
    {
        using var context = new BlogContext(new DbContextOptionsBuilder<BlogContext>()
            .AllowManyDialects().UseAdoNetMySqlWithoutDetection("Server=localhost").Options);

        var mapping = context.GetService<IRelationalTypeMappingSource>().FindMapping(typeof(bool));

        Assert.NotNull(mapping);
        Assert.Equal("TINYINT(1)", mapping!.StoreType);
    }

    [Fact]
    public void A_bit_one_store_type_is_unsigned_integer_by_default()
    {
        using var context = new BlogContext(new DbContextOptionsBuilder<BlogContext>()
            .AllowManyDialects().UseAdoNetMySqlWithoutDetection("Server=localhost").Options);

        var mapping = context.GetService<IRelationalTypeMappingSource>().FindMapping("BIT(1)");

        Assert.NotNull(mapping);
        Assert.Equal(typeof(ulong), mapping!.ClrType);
    }

    [Fact]
    public void Boolean_mapping_can_fall_back_to_the_core_integer_mapping()
    {
        using var context = new BlogContext(new DbContextOptionsBuilder<BlogContext>()
            .AllowManyDialects()
            .UseAdoNetMySqlWithoutDetection("Server=localhost", options => options.DefaultDataTypeMappings(m => m.WithClrBoolean(MySqlBooleanType.None)))
            .Options);

        var mapping = context.GetService<IRelationalTypeMappingSource>().FindMapping(typeof(bool));

        Assert.NotNull(mapping);
        Assert.Equal("INT", mapping!.StoreType);
    }

    [Theory]
    [InlineData(MySqlBooleanType.TinyInt1, "TINYINT(1)")]
    [InlineData(MySqlBooleanType.Bit1, "BIT(1)")]
    public void Boolean_clr_type_uses_the_selected_default_store_type(MySqlBooleanType type, string expected)
    {
        using var context = new BlogContext(new DbContextOptionsBuilder<BlogContext>()
            .AllowManyDialects()
            .UseAdoNetMySqlWithoutDetection("Server=localhost", options => options.DefaultDataTypeMappings(m => m.WithClrBoolean(type)))
            .Options);

        var mapping = context.GetService<IRelationalTypeMappingSource>().FindMapping(typeof(bool));

        Assert.NotNull(mapping);
        Assert.Equal(expected, mapping!.StoreType);
    }

    [Theory]
    [InlineData(typeof(Guid), "char(36)", typeof(Guid))]
    [InlineData(typeof(sbyte), "tinyint", typeof(sbyte))]
    [InlineData(typeof(ulong), "bigint unsigned", typeof(ulong))]
    public void Explicit_native_store_types_keep_the_dialect_clr_mapping(Type clrType, string storeType, Type expectedProviderType)
    {
        using var context = new BlogContext(
            new DbContextOptionsBuilder<BlogContext>()
                .AllowManyDialects()
                .UseAdoNetMySqlWithoutDetection("Server=localhost")
                .Options);

        var mapping = context.GetService<IRelationalTypeMappingSource>().FindMapping(clrType, storeType);

        Assert.NotNull(mapping);
        Assert.Equal(expectedProviderType, mapping!.Converter?.ProviderClrType ?? mapping.ClrType);
        Assert.Equal(storeType, mapping.StoreType, ignoreCase: true);
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;

namespace pengdows.efcore.adonet.postgresql.Tests;

public sealed class PostgreSqlDateTimeTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public void DateTime_extremes_remain_infinity_sentinels_when_timestamp_parameters_are_configured()
    {
        using var context = fixture.CreateContext<MappingContext>(options => new MappingContext(options));
        var mappings = context.GetService<IRelationalTypeMappingSource>();
        using var command = new NpgsqlCommand();

        (string StoreType, string SqlType, NpgsqlDbType DbType)[] timestampTypes =
        [
            ("timestamp without time zone", "TIMESTAMP", NpgsqlDbType.Timestamp),
            ("timestamp(6) without time zone", "TIMESTAMP", NpgsqlDbType.Timestamp),
            ("timestamp with time zone", "TIMESTAMPTZ", NpgsqlDbType.TimestampTz)
        ];

        foreach (var (storeType, sqlType, dbType) in timestampTypes)
        {
            var mapping = Assert.IsAssignableFrom<RelationalTypeMapping>(mappings.FindMapping(typeof(DateTime), storeType));
            Assert.Contains("PostgreSql", mapping.GetType().Name, StringComparison.Ordinal);
            Assert.Equal($"{sqlType} 'infinity'", mapping.GenerateSqlLiteral(DateTime.MaxValue));
            Assert.Equal($"{sqlType} '-infinity'", mapping.GenerateSqlLiteral(DateTime.MinValue));
            foreach (var value in new[] { DateTime.MinValue, DateTime.MaxValue })
            {
                var parameter = mapping.CreateParameter(command, "@value", value, nullable: false);
                var npgsqlParameter = Assert.IsType<NpgsqlParameter>(parameter);
                Assert.Equal(value, npgsqlParameter.Value);
                Assert.Equal(dbType, npgsqlParameter.NpgsqlDbType);
                command.Parameters.Clear();
            }
        }

        var dateMapping = Assert.IsAssignableFrom<RelationalTypeMapping>(mappings.FindMapping(typeof(DateOnly), "date"));
        Assert.Equal("DATE 'infinity'", dateMapping.GenerateSqlLiteral(DateOnly.MaxValue));
        Assert.Equal("DATE '-infinity'", dateMapping.GenerateSqlLiteral(DateOnly.MinValue));
    }

    private sealed class MappingContext(DbContextOptions<MappingContext> options) : DbContext(options)
    {
    }
}

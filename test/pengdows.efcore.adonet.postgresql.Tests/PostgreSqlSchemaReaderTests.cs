using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Scaffolding;

namespace pengdows.efcore.adonet.postgresql.Tests;

public sealed class PostgreSqlSchemaReaderTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task Reads_descending_and_partial_indexes_from_the_catalog()
    {
        await using var context = fixture.CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            "CREATE INDEX \"IX_Blogs_Name_Descending\" ON \"Blogs\" (\"Name\" DESC) WHERE \"IsActive\"",
            TestContext.Current.CancellationToken);
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync(TestContext.Current.CancellationToken);

        var model = PostgreSqlDialect.Instance.SchemaReader!.Read(
            connection,
            new DatabaseModelFactoryOptions(["Blogs"]),
            PostgreSqlDialect.Instance.Sql);

        var index = Assert.Single(Assert.Single(model.Tables).Indexes);
        Assert.Equal("IX_Blogs_Name_Descending", index.Name);
        Assert.Equal(["Name"], index.Columns.Select(column => column.Name));
        Assert.Equal([true], index.IsDescending);
        Assert.Equal("\"IsActive\"", index.Filter);
    }
}

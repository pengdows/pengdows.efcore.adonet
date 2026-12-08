namespace pengdows.efcore.adonet.Specification.Tests.PostgreSql;

public partial class UpdateSqlGeneratorPostgreSqlTest
{
    public override void GenerateNextSequenceValueOperation_correctly_handles_schemas()
    {
        var sql = CreateSqlGenerator().GenerateNextSequenceValueOperation("mysequence", "dbo");

        Assert.Equal("SELECT nextval('\"dbo\".\"mysequence\"')", sql);
    }
}

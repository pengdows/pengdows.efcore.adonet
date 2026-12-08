using Microsoft.EntityFrameworkCore.Migrations;
using pengdows.efcore.adonet.Migrations;

namespace pengdows.efcore.adonet.postgresql;

internal sealed class PostgreSqlHistoryRepository(HistoryRepositoryDependencies dependencies, IAdoNetDialect dialect)
    : AdoNetHistoryRepository(dependencies, dialect)
{
    public override string GetBeginIfNotExistsScript(string migrationId)
        => BeginConditionalScript("NOT EXISTS", migrationId);

    public override string GetBeginIfExistsScript(string migrationId)
        => BeginConditionalScript("EXISTS", migrationId);

    public override string GetEndIfScript()
        => "    END IF;\nEND $EF$;";

    private string BeginConditionalScript(string predicate, string migrationId)
    {
        var table = SqlGenerationHelper.DelimitIdentifier(TableName, TableSchema);
        var column = SqlGenerationHelper.DelimitIdentifier(MigrationIdColumnName);
        var literal = "'" + migrationId.Replace("'", "''", StringComparison.Ordinal) + "'";
        return $"DO $EF$\nBEGIN\n    IF {predicate}(SELECT 1 FROM {table} WHERE {column} = {literal}) THEN\n";
    }
}

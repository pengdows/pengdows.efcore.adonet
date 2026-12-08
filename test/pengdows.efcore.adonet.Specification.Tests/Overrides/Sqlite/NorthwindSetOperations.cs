namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

public partial class NorthwindSetOperationsQuerySqliteTest
{
    public override async Task Client_eval_Union_FirstOrDefault(bool async)
        => Assert.Equal(
            global::Microsoft.EntityFrameworkCore.Diagnostics.RelationalStrings.SetOperationsNotAllowedAfterClientEvaluation,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.Client_eval_Union_FirstOrDefault(async))).Message);
}

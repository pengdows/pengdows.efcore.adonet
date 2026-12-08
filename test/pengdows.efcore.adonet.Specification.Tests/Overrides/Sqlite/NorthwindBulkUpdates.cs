namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

public partial class NorthwindBulkUpdatesSqliteTest
{
    [global::Xunit.Theory(Skip = "Issue#28886")]
    public override Task Update_with_cross_join_left_join_set_constant(bool async)
        => Task.CompletedTask;
}

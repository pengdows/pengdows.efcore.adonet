namespace pengdows.efcore.adonet.Specification.Tests.MySql;

public partial class NorthwindSetOperationsQueryMySqlTest
{
    [MemberData(nameof(IsAsyncData))]
    public override async Task Client_eval_Union_FirstOrDefault(bool async)
        => await Assert.ThrowsAsync<InvalidOperationException>(() => base.Client_eval_Union_FirstOrDefault(async));
}

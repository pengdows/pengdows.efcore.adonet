namespace pengdows.efcore.adonet.Specification.Tests.MariaDb;

public partial class NorthwindSetOperationsQueryMariaDbTest
{
    [MemberData(nameof(IsAsyncData))]
    public override async Task Client_eval_Union_FirstOrDefault(bool async)
        => await Assert.ThrowsAsync<InvalidOperationException>(() => base.Client_eval_Union_FirstOrDefault(async));
}

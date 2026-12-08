namespace pengdows.efcore.adonet.Specification.Tests.MariaDb;

public partial class TPCGearsOfWarQueryMariaDbTest
{
    [ConditionalTheory(Skip = "[SKIP:MariaDB] MariaDB cannot bind the outer-row LIMIT/OFFSET parameter used by EF's pushdown cases.")]
    [MemberData(nameof(IsAsyncData))]
    public override Task Take_without_orderby_followed_by_orderBy_is_pushed_down1(bool async)
        => base.Take_without_orderby_followed_by_orderBy_is_pushed_down1(async);

    [ConditionalTheory(Skip = "[SKIP:MariaDB] MariaDB cannot bind the outer-row LIMIT/OFFSET parameter used by EF's pushdown cases.")]
    [MemberData(nameof(IsAsyncData))]
    public override Task Take_without_orderby_followed_by_orderBy_is_pushed_down2(bool async)
        => base.Take_without_orderby_followed_by_orderBy_is_pushed_down2(async);

    [ConditionalTheory(Skip = "[SKIP:MariaDB] MySQL does not accept a correlated column expression in LIMIT/OFFSET; EF's ElementAt probe requires OFFSET to use the outer row's Id.")]
    [MemberData(nameof(IsAsyncData))]
    public override Task Where_subquery_with_ElementAt_using_column_as_index(bool async)
        => base.Where_subquery_with_ElementAt_using_column_as_index(async);
}

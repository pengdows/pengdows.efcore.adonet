namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

public partial class NorthwindIncludeNoTrackingQuerySqliteTest
{
    public override async Task Include_collection_with_last_no_orderby(bool async)
        => Assert.Equal(
            global::Microsoft.EntityFrameworkCore.Diagnostics.RelationalStrings.LastUsedWithoutOrderBy(nameof(Enumerable.Last)),
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.Include_collection_with_last_no_orderby(async))).Message);
}

public partial class NorthwindEFPropertyIncludeQuerySqliteTest
{
    public override async Task Include_collection_with_last_no_orderby(bool async)
        => Assert.Equal(
            global::Microsoft.EntityFrameworkCore.Diagnostics.RelationalStrings.LastUsedWithoutOrderBy(nameof(Enumerable.Last)),
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.Include_collection_with_last_no_orderby(async))).Message);
}

public partial class NorthwindStringIncludeQuerySqliteTest
{
    public override async Task Include_collection_with_last_no_orderby(bool async)
        => Assert.Equal(
            global::Microsoft.EntityFrameworkCore.Diagnostics.RelationalStrings.LastUsedWithoutOrderBy(nameof(Enumerable.Last)),
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.Include_collection_with_last_no_orderby(async))).Message);
}

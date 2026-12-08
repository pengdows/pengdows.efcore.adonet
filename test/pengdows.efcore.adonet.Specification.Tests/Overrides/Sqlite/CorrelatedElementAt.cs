using Microsoft.Data.Sqlite;

namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

public partial class GearsOfWarQuerySqliteTest
{
    public override async Task Where_subquery_with_ElementAt_using_column_as_index(bool async)
    {
        var exception = await Assert.ThrowsAsync<SqliteException>(
            () => base.Where_subquery_with_ElementAt_using_column_as_index(async));

        Assert.Equal("SQLite Error 1: 'no such column: s.Id'.", exception.Message);
    }
}

public partial class TPTGearsOfWarQuerySqliteTest
{
    public override async Task Where_subquery_with_ElementAt_using_column_as_index(bool async)
    {
        var exception = await Assert.ThrowsAsync<SqliteException>(
            () => base.Where_subquery_with_ElementAt_using_column_as_index(async));

        Assert.Equal("SQLite Error 1: 'no such column: s.Id'.", exception.Message);
    }
}

public partial class TPCGearsOfWarQuerySqliteTest
{
    public override async Task Where_subquery_with_ElementAt_using_column_as_index(bool async)
    {
        var exception = await Assert.ThrowsAsync<SqliteException>(
            () => base.Where_subquery_with_ElementAt_using_column_as_index(async));

        Assert.Equal("SQLite Error 1: 'no such column: s.Id'.", exception.Message);
    }
}

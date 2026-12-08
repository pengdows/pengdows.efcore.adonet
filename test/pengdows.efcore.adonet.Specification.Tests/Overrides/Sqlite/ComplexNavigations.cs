namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

public partial class ComplexNavigationsQuerySqliteTest
{
    public override Task GroupJoin_client_method_in_OrderBy(bool async)
        => AssertTranslationFailed(() => base.GroupJoin_client_method_in_OrderBy(async));
}

public partial class ComplexNavigationsSharedTypeQuerySqliteTest
{
    public override Task GroupJoin_client_method_in_OrderBy(bool async)
        => AssertTranslationFailed(() => base.GroupJoin_client_method_in_OrderBy(async));
}

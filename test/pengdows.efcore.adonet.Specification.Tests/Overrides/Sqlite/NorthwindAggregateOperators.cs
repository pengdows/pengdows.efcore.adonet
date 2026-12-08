namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

public partial class NorthwindAggregateOperatorsQuerySqliteTest
{
    public override Task Contains_with_local_anonymous_type_array_closure(bool async)
        => AssertTranslationFailed(() => base.Contains_with_local_anonymous_type_array_closure(async));

    public override Task Contains_with_local_tuple_array_closure(bool async)
        => AssertTranslationFailed(() => base.Contains_with_local_tuple_array_closure(async));
}

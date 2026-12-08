namespace pengdows.efcore.adonet.Specification.Tests.MySql;

public partial class OptionalDependentQueryMySqlTest
{
    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public override Task Filter_nested_optional_dependent_with_all_optional_compared_to_null(bool async) => base.Filter_nested_optional_dependent_with_all_optional_compared_to_null(async);
    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public override Task Filter_nested_optional_dependent_with_all_optional_compared_to_not_null(bool async) => base.Filter_nested_optional_dependent_with_all_optional_compared_to_not_null(async);
}

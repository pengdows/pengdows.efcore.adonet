namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

public partial class NorthwindMiscellaneousQuerySqliteTest
{
    private string? InstanceMethod(global::Microsoft.EntityFrameworkCore.TestModels.Northwind.Customer customer)
        => customer.City;

    private static string? StaticMethod(
        NorthwindMiscellaneousQuerySqliteTest containingClass,
        global::Microsoft.EntityFrameworkCore.TestModels.Northwind.Customer customer)
        => customer.City;

    public override async Task Client_code_using_instance_method_throws(bool async)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => AssertQuery(
            async,
            source => source.Set<global::Microsoft.EntityFrameworkCore.TestModels.Northwind.Customer>()
                .Select(customer => InstanceMethod(customer))));
        Assert.Equal(
            global::Microsoft.EntityFrameworkCore.Diagnostics.CoreStrings.ClientProjectionCapturingConstantInMethodInstance(
                "pengdows.efcore.adonet.Specification.Tests.Sqlite.NorthwindMiscellaneousQuerySqliteTest",
                "InstanceMethod"),
            exception.Message);
    }

    public override async Task Client_code_using_instance_in_static_method(bool async)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => AssertQuery(
            async,
            source => source.Set<global::Microsoft.EntityFrameworkCore.TestModels.Northwind.Customer>()
                .Select(customer => StaticMethod(this, customer))));
        Assert.Equal(
            global::Microsoft.EntityFrameworkCore.Diagnostics.CoreStrings.ClientProjectionCapturingConstantInMethodArgument(
                "pengdows.efcore.adonet.Specification.Tests.Sqlite.NorthwindMiscellaneousQuerySqliteTest",
                "StaticMethod"),
            exception.Message);
    }

    public override async Task Client_code_using_instance_in_anonymous_type(bool async)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => AssertQuery(
            async,
            source => source.Set<global::Microsoft.EntityFrameworkCore.TestModels.Northwind.Customer>()
                .Select(_ => new { A = this })));
        Assert.Equal(
            global::Microsoft.EntityFrameworkCore.Diagnostics.CoreStrings.ClientProjectionCapturingConstantInTree(
                "pengdows.efcore.adonet.Specification.Tests.Sqlite.NorthwindMiscellaneousQuerySqliteTest"),
            exception.Message);
    }

    public override Task Client_code_unknown_method(bool async)
        => AssertTranslationFailed(() => base.Client_code_unknown_method(async));

    public override Task Entity_equality_through_subquery_composite_key(bool async)
        => Assert.ThrowsAsync<InvalidOperationException>(() => base.Entity_equality_through_subquery_composite_key(async));

    public override Task Max_on_empty_sequence_throws(bool async)
        => Assert.ThrowsAsync<InvalidOperationException>(() => base.Max_on_empty_sequence_throws(async));

    public override Task Where_nanosecond_and_microsecond_component(bool async)
        => AssertTranslationFailed(() => base.Where_nanosecond_and_microsecond_component(async));

    public override Task Select_expression_datetime_add_month(bool async)
    {
        Func<global::Microsoft.EntityFrameworkCore.TestUtilities.ISetSource,
            IQueryable<global::Microsoft.EntityFrameworkCore.TestModels.Northwind.Order>> query = source =>
            source.Set<global::Microsoft.EntityFrameworkCore.TestModels.Northwind.Order>()
                .Where(order => order.OrderDate != null)
                .Select(order => new global::Microsoft.EntityFrameworkCore.TestModels.Northwind.Order
                {
                    OrderDate = order.OrderDate!.Value.AddMonths(1)
                });

        return AssertQuery(async, query, query, elementAsserter: (expected, actual) =>
            {
                Assert.Equal(expected!.OrderDate.HasValue, actual!.OrderDate.HasValue);
                if (expected.OrderDate.HasValue && actual.OrderDate.HasValue)
                {
                    var difference = expected.OrderDate.Value - actual.OrderDate.Value;
                    Assert.InRange(difference.Days, -3, 0);
                    Assert.Equal(0, difference.Hours);
                    Assert.Equal(0, difference.Minutes);
                    Assert.Equal(0, difference.Seconds);
                    Assert.Equal(0, difference.Milliseconds);
                    Assert.Equal(0, difference.Microseconds);
                }
            });
    }
}

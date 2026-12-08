namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

[Collection(SingleWriter.Sqlite)]
public partial class NorthwindSelectQuerySqliteTest(NorthwindQueryAdoNetFixture<SqliteHost> fixture) : NorthwindSelectQueryAdoNetTest<SqliteHost>(fixture)
{
    public override Task SelectMany_with_collection_being_correlated_subquery_which_references_non_mapped_properties_from_inner_and_outer_entity(bool async)
        => AssertUnableToTranslateEFProperty(() => base.SelectMany_with_collection_being_correlated_subquery_which_references_non_mapped_properties_from_inner_and_outer_entity(async));

    private static async Task AssertUnableToTranslateEFProperty(Func<Task> query)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(query);
        Assert.Contains("Translation of 'EF.Property", exception.Message);
    }
}

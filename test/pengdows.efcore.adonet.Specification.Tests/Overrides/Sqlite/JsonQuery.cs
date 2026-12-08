namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

public partial class JsonQuerySqliteTest
{
    public override Task Json_predicate_on_byte_array(bool async)
        => Assert.ThrowsAsync<global::Xunit.Sdk.EqualException>(() => base.Json_predicate_on_byte_array(async));

    public override Task Json_collection_index_in_projection_using_untranslatable_client_method(bool async)
        => AssertTranslationFailed(() => base.Json_collection_index_in_projection_using_untranslatable_client_method(async));

    public override Task Json_collection_index_in_projection_using_untranslatable_client_method2(bool async)
        => AssertTranslationFailed(() => base.Json_collection_index_in_projection_using_untranslatable_client_method2(async));
}

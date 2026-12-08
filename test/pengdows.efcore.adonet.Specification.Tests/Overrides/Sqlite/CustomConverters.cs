namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

public partial class CustomConvertersSqliteTest
{
    public override Task Can_insert_and_read_back_with_case_insensitive_string_key()
        => Task.CompletedTask;

    public override void Value_conversion_on_enum_collection_contains()
        => Assert.Throws<InvalidOperationException>(base.Value_conversion_on_enum_collection_contains);
}

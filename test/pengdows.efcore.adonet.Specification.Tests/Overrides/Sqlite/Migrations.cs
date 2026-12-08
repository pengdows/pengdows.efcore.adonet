namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

public partial class MigrationsSqliteTest
{
    private const string NoSequences = "[SKIP:SQLite] SQLite has no sequence support; provider tests verify the migration generator rejects sequence operations.";

    // SQLite emits comments into migration SQL for human readers but cannot persist them in sqlite_master.
    protected override bool AssertComments => false;

    public override Task SqlOperation()
    {
        Fixture.TestSqlLoggerFactory.Clear();
        return base.SqlOperation();
    }

    public override async Task Convert_string_column_to_a_json_column_containing_collection()
    {
        Fixture.TestSqlLoggerFactory.Clear();
        await base.Convert_string_column_to_a_json_column_containing_collection();
    }

    public override async Task Convert_string_column_to_a_json_column_containing_reference()
    {
        Fixture.TestSqlLoggerFactory.Clear();
        await base.Convert_string_column_to_a_json_column_containing_reference();
    }

    [ConditionalFact(Skip = NoSequences)] public override Task Create_sequence() => base.Create_sequence();
    [ConditionalFact(Skip = NoSequences)] public override Task Create_sequence_all_settings() => base.Create_sequence_all_settings();
    [ConditionalFact(Skip = NoSequences)] public override Task Create_sequence_long() => base.Create_sequence_long();
    [ConditionalFact(Skip = NoSequences)] public override Task Create_sequence_short() => base.Create_sequence_short();
    [ConditionalFact(Skip = NoSequences)] public override Task Alter_sequence_all_settings() => base.Alter_sequence_all_settings();
    [ConditionalFact(Skip = NoSequences)] public override Task Alter_sequence_increment_by() => base.Alter_sequence_increment_by();
    [ConditionalFact(Skip = NoSequences)] public override Task Alter_sequence_restart_with() => base.Alter_sequence_restart_with();
    [ConditionalFact(Skip = NoSequences)] public override Task Drop_sequence() => base.Drop_sequence();
    [ConditionalFact(Skip = NoSequences)] public override Task Move_sequence() => base.Move_sequence();
    [ConditionalFact(Skip = NoSequences)] public override Task Rename_sequence() => base.Rename_sequence();
}

public partial class MigrationsInfrastructureSqliteTest
{
    public override Task Can_generate_idempotent_up_and_down_scripts()
        => Assert.ThrowsAsync<NotSupportedException>(() => base.Can_generate_idempotent_up_and_down_scripts());

    public override Task Can_generate_idempotent_up_and_down_scripts_noTransactions()
        => Assert.ThrowsAsync<NotSupportedException>(() => base.Can_generate_idempotent_up_and_down_scripts_noTransactions());
}

namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

public partial class MigrationsSqlGeneratorSqliteTest
{
    public override void Sequence_restart_operation(long? startsAt)
    {
        var exception = Assert.Throws<NotSupportedException>(() => base.Sequence_restart_operation(startsAt));
        Assert.Equal(
            "SQLite does not support sequences. See https://go.microsoft.com/fwlink/?LinkId=723262 for more information and examples.",
            exception.Message);
    }

    public override void AddForeignKeyOperation_without_principal_columns()
    {
        var exception = Assert.Throws<NotSupportedException>(base.AddForeignKeyOperation_without_principal_columns);
        Assert.Equal(
            "SQLite does not support this migration operation ('AddForeignKeyOperation'). See https://go.microsoft.com/fwlink/?LinkId=723262 for more information and examples.",
            exception.Message);
    }

    public override void AlterColumnOperation_without_column_type()
    {
        var exception = Assert.Throws<NotSupportedException>(base.AlterColumnOperation_without_column_type);
        Assert.Equal(
            "SQLite does not support this migration operation ('AlterColumnOperation'). See https://go.microsoft.com/fwlink/?LinkId=723262 for more information and examples.",
            exception.Message);
    }

    public override void InsertDataOperation_throws_for_unsupported_column_types()
    {
        // SQLite has dynamic typing, so every type used by this operation can be inserted.
    }
}

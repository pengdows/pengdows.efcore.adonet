namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

public partial class MiscellaneousTranslationsSqliteTest
{
    public override Task Convert_ToDecimal()
        => AssertTranslationFailed(base.Convert_ToDecimal);
}

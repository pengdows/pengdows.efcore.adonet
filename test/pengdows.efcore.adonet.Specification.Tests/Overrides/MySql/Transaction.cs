namespace pengdows.efcore.adonet.Specification.Tests.MySql;

public partial class TransactionMySqlTest
{
    public override void SaveChanges_allows_nested_ambient_transactions()
    {
        if (string.Equals(Environment.GetEnvironmentVariable("PENGDOWS_MYSQL_DRIVER"), "MySql.Data", StringComparison.OrdinalIgnoreCase))
        {
            throw new CapabilitySkipException(
                "[SKIP:MySql.Data] This driver's nested TransactionScope commit reads Transaction.Current after the inner scope is complete.");
        }

        base.SaveChanges_allows_nested_ambient_transactions();
    }
}

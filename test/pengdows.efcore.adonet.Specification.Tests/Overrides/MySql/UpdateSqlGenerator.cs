using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.EntityFrameworkCore.Update;
using pengdows.efcore.adonet.mysql;

namespace pengdows.efcore.adonet.Specification.Tests.MySql;

// EF's generic DML generator fixtures put their model in dbo. MySQL has no schemas, and these tests are about generated DML,
// so map that fixture-only schema away instead of testing the provider's intentional default Throw behavior.
public sealed class MySqlSchemaIgnoringTestHost : MySqlHost
{
    public override IAdoNetDialect Dialect
        => MySqlDialect.Instance.WithSchemaBehavior(MySqlSchemaBehavior.Ignore);
}

public partial class UpdateSqlGeneratorMySqlTest
{
    protected override TestHelpers TestHelpers
        => AdoNetTestHelpers<MySqlSchemaIgnoringTestHost>.Instance;

    protected override IUpdateSqlGenerator CreateSqlGenerator()
        => UpdateSqlGeneratorSupport.Create<MySqlSchemaIgnoringTestHost>(TestHelpers);
}

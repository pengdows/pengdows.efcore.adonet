using Microsoft.EntityFrameworkCore.TestModels.Northwind;

namespace pengdows.efcore.adonet.Specification.Tests.MariaDb;

public partial class FunkyDataQueryMariaDbTest
{
    [MemberData(nameof(IsAsyncData))]
    public override Task String_FirstOrDefault_and_LastOrDefault(bool async)
        => base.String_FirstOrDefault_and_LastOrDefault(async);
}

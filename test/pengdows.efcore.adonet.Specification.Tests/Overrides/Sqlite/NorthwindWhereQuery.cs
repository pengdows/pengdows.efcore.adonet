namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

[Collection(SingleWriter.Sqlite)]
public partial class NorthwindWhereQuerySqliteTest(NorthwindQueryAdoNetFixture<SqliteHost> fixture) : NorthwindWhereQueryAdoNetTest<SqliteHost>(fixture);

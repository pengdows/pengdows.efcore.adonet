namespace pengdows.efcore.adonet.sqlite;

/// <summary>
///     SQLite's model options, as Microsoft's SQLite provider has them: a table that can't take RETURNING (one with triggers,
///     or a virtual table) reads its keys with <c>last_insert_rowid()</c> and checks its rows with <c>changes()</c>; a column
///     made the table's <c>AUTOINCREMENT</c> key. Behaviour reference (not copied):
///     https://github.com/dotnet/efcore/blob/v10.0.11/src/EFCore.Sqlite.Core/Extensions/SqliteTableBuilderExtensions.cs
/// </summary>
public static class SqliteModelOptionsExtensions
{
    internal const string UseSqlReturningClauseAnnotation = "Sqlite:UseSqlReturningClause";

    internal const string SridAnnotation = "Sqlite:Srid";

    // The name this provider wrote before it adopted Microsoft's: still read, so existing models keep their SRID.
    internal const string LegacySridAnnotation = "AdoNet:Sqlite:Srid";

}

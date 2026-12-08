using Microsoft.EntityFrameworkCore.Migrations;

namespace Microsoft.EntityFrameworkCore.Migrations;

/// <summary>SQLite migration builder helpers.</summary>
public static class SqliteMigrationBuilderExtensions
{
    public static bool IsSqlite(this MigrationBuilder migrationBuilder)
        => string.Equals(migrationBuilder.ActiveProvider, "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.Ordinal)
            || migrationBuilder.ActiveProvider?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true;
}

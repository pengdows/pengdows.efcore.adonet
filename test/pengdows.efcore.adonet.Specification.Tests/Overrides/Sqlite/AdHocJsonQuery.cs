namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

/// <summary>Matches the additional SQLite-only raw JSON rows used by the upstream JSON query fixture.</summary>
public partial class AdHocJsonQuerySqliteTest
{
    protected override async Task Seed21006(Context21006 context)
    {
        await base.Seed21006(context);
        await JsonFixtureSeeds.SeedMissingScalars(context.Database);
    }

    protected override async Task Seed29219(DbContext context)
    {
        await base.Seed29219(context);
        await JsonFixtureSeeds.SeedNullableJsonRows(context.Database);
    }

    protected override async Task Seed34960(Context34960 context)
    {
        await base.Seed34960(context);
        await JsonFixtureSeeds.SeedMismatchedJsonShapes(context.Database);
    }
}

public partial class AdHocJsonQueryCoreSqliteTest
{
    protected override async Task Seed21006(Context21006 context)
    {
        await base.Seed21006(context);
        await JsonFixtureSeeds.SeedMissingScalars(context.Database);
    }

    protected override async Task Seed29219(DbContext context)
    {
        await base.Seed29219(context);
        await JsonFixtureSeeds.SeedNullableJsonRows(context.Database);
    }

    protected override async Task Seed34960(Context34960 context)
    {
        await base.Seed34960(context);
        await JsonFixtureSeeds.SeedMismatchedJsonShapes(context.Database);
    }
}

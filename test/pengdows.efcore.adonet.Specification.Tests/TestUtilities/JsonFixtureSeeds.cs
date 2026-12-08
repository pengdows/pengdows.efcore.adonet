using System.Globalization;

namespace pengdows.efcore.adonet.Specification.Tests;

/// <summary>Provider-neutral raw JSON fixtures for relational JSON tests.</summary>
internal static class JsonFixtureSeeds
{
    // SQLite's upstream JsonQuerySqliteTest seeds these malformed-but-valid JSON shapes after the shared baseline row.
    // The relational and core ad-hoc adapters are separate test classes, so both need the provider's extra fixture rows.
    public static async Task SeedMissingScalars(DatabaseFacade database)
    {
        await database.ExecuteSqlAsync(
            $$$"""
INSERT INTO "Entities" ("Collection", "OptionalReference", "RequiredReference", "Id", "Name")
VALUES (
'[{"Text":"e2 c1","NestedCollection":[{"DoB":"2000-01-01T00:00:00","Text":"e2 c1 c1"},{"DoB":"2000-01-01T00:00:00","Text":"e2 c1 c2"}],"NestedOptionalReference":{"DoB":"2000-01-01T00:00:00","Text":"e2 c1 nor"},"NestedRequiredReference":{"DoB":"2000-01-01T00:00:00","Text":"e2 c1 nrr"}},{"Text":"e2 c2","NestedCollection":[{"DoB":"2000-01-01T00:00:00","Text":"e2 c2 c1"},{"DoB":"2000-01-01T00:00:00","Text":"e2 c2 c2"}],"NestedOptionalReference":{"DoB":"2000-01-01T00:00:00","Text":"e2 c2 nor"},"NestedRequiredReference":{"DoB":"2000-01-01T00:00:00","Text":"e2 c2 nrr"}}]',
'{"Text":"e2 or","NestedCollection":[{"DoB":"2000-01-01T00:00:00","Text":"e2 or c1"},{"DoB":"2000-01-01T00:00:00","Text":"e2 or c2"}],"NestedOptionalReference":{"DoB":"2000-01-01T00:00:00","Text":"e2 or nor"},"NestedRequiredReference":{"DoB":"2000-01-01T00:00:00","Text":"e2 or nrr"}}',
'{"Text":"e2 rr","NestedCollection":[{"DoB":"2000-01-01T00:00:00","Text":"e2 rr c1"},{"DoB":"2000-01-01T00:00:00","Text":"e2 rr c2"}],"NestedOptionalReference":{"DoB":"2000-01-01T00:00:00","Text":"e2 rr nor"},"NestedRequiredReference":{"DoB":"2000-01-01T00:00:00","Text":"e2 rr nrr"}}',
2,
'e2')
""");

        await database.ExecuteSqlAsync(
            $$$"""
INSERT INTO "Entities" ("Collection", "OptionalReference", "RequiredReference", "Id", "Name")
VALUES (
'[{"Number":7,"Text":"e3 c1","NestedCollection":[{"Text":"e3 c1 c1"},{"Text":"e3 c1 c2"}],"NestedOptionalReference":{"Text":"e3 c1 nor"},"NestedRequiredReference":{"Text":"e3 c1 nrr"}},{"Number":7,"Text":"e3 c2","NestedCollection":[{"Text":"e3 c2 c1"},{"Text":"e3 c2 c2"}],"NestedOptionalReference":{"Text":"e3 c2 nor"},"NestedRequiredReference":{"Text":"e3 c2 nrr"}}]',
'{"Number":7,"Text":"e3 or","NestedCollection":[{"Text":"e3 or c1"},{"Text":"e3 or c2"}],"NestedOptionalReference":{"Text":"e3 or nor"},"NestedRequiredReference":{"Text":"e3 or nrr"}}',
'{"Number":7,"Text":"e3 rr","NestedCollection":[{"Text":"e3 rr c1"},{"Text":"e3 rr c2"}],"NestedOptionalReference":{"Text":"e3 rr nor"},"NestedRequiredReference":{"Text":"e3 rr nrr"}}',
3,
'e3')
""");

        await database.ExecuteSqlAsync(
            $$$"""
INSERT INTO "Entities" ("Collection", "OptionalReference", "RequiredReference", "Id", "Name")
VALUES (
'[{"Number":null,"Text":"e4 c1","NestedCollection":[{"Text":"e4 c1 c1"},{"Text":"e4 c1 c2"}],"NestedOptionalReference":{"Text":"e4 c1 nor"},"NestedRequiredReference":{"Text":"e4 c1 nrr"}},{"Number":null,"Text":"e4 c2","NestedCollection":[{"Text":"e4 c2 c1"},{"Text":"e4 c2 c2"}],"NestedOptionalReference":{"Text":"e4 c2 nor"},"NestedRequiredReference":{"Text":"e4 c2 nrr"}}]',
'{"Number":null,"Text":"e4 or","NestedCollection":[{"Text":"e4 or c1"},{"Text":"e4 or c2"}],"NestedOptionalReference":{"Text":"e4 or nor"},"NestedRequiredReference":{"Text":"e4 or nrr"}}',
'{"Number":null,"Text":"e4 rr","NestedCollection":[{"Text":"e4 rr c1"},{"Text":"e4 rr c2"}],"NestedOptionalReference":{"Text":"e4 rr nor"},"NestedRequiredReference":{"Text":"e4 rr nrr"}}',
4,
'e4')
""");

        await database.ExecuteSqlAsync(
            $$$"""
INSERT INTO "Entities" ("Collection", "OptionalReference", "RequiredReference", "Id", "Name")
VALUES (
'[{"Number":7,"Text":"e5 c1","NestedCollection":[{"DoB":"2000-01-01T00:00:00","Text":"e5 c1 c1"},{"DoB":"2000-01-01T00:00:00","Text":"e5 c1 c2"}],"NestedOptionalReference":{"DoB":"2000-01-01T00:00:00","Text":"e5 c1 nor"}},{"Number":7,"Text":"e5 c2","NestedCollection":[{"DoB":"2000-01-01T00:00:00","Text":"e5 c2 c1"},{"DoB":"2000-01-01T00:00:00","Text":"e5 c2 c2"}],"NestedOptionalReference":{"DoB":"2000-01-01T00:00:00","Text":"e5 c2 nor"}}]',
'{"Number":7,"Text":"e5 or","NestedCollection":[{"DoB":"2000-01-01T00:00:00","Text":"e5 or c1"},{"DoB":"2000-01-01T00:00:00","Text":"e5 or c2"}],"NestedOptionalReference":{"DoB":"2000-01-01T00:00:00","Text":"e5 or nor"}}',
'{"Number":7,"Text":"e5 rr","NestedCollection":[{"DoB":"2000-01-01T00:00:00","Text":"e5 rr c1"},{"DoB":"2000-01-01T00:00:00","Text":"e5 rr c2"}],"NestedOptionalReference":{"DoB":"2000-01-01T00:00:00","Text":"e5 rr nor"}}',
5,
'e5')
""");

        await database.ExecuteSqlAsync(
            $$$"""
INSERT INTO "Entities" ("Collection", "OptionalReference", "RequiredReference", "Id", "Name")
VALUES (
'[{"Number":7,"Text":"e6 c1","NestedCollection":[{"DoB":"2000-01-01T00:00:00","Text":"e6 c1 c1"},{"DoB":"2000-01-01T00:00:00","Text":"e6 c1 c2"}],"NestedOptionalReference":{"DoB":"2000-01-01T00:00:00","Text":"e6 c1 nor"},"NestedRequiredReference":null},{"Number":7,"Text":"e6 c2","NestedCollection":[{"DoB":"2000-01-01T00:00:00","Text":"e6 c2 c1"},{"DoB":"2000-01-01T00:00:00","Text":"e6 c2 c2"}],"NestedOptionalReference":{"DoB":"2000-01-01T00:00:00","Text":"e6 c2 nor"},"NestedRequiredReference":null}]',
'{"Number":7,"Text":"e6 or","NestedCollection":[{"DoB":"2000-01-01T00:00:00","Text":"e6 or c1"},{"DoB":"2000-01-01T00:00:00","Text":"e6 or c2"}],"NestedOptionalReference":{"DoB":"2000-01-01T00:00:00","Text":"e6 or nor"},"NestedRequiredReference":null}',
'{"Number":7,"Text":"e6 rr","NestedCollection":[{"DoB":"2000-01-01T00:00:00","Text":"e6 rr c1"},{"DoB":"2000-01-01T00:00:00","Text":"e6 rr c2"}],"NestedOptionalReference":{"DoB":"2000-01-01T00:00:00","Text":"e6 rr nor"},"NestedRequiredReference":null}',
6,
'e6')
""");
    }

    public static Task SeedNullableJsonRows(DatabaseFacade database)
        => database.ExecuteSqlAsync(
            $$"""
INSERT INTO "Entities" ("Id", "Reference", "Collection")
VALUES(3, '{ "NonNullableScalar" : 30 }', '[{ "NonNullableScalar" : 10001 }]')
""");

    public static async Task SeedMismatchedJsonShapes(DatabaseFacade database)
    {
        await database.ExecuteSqlAsync(
            $$"""
INSERT INTO "Entities" ("Collection", "Reference", "Id")
VALUES('null', 'null', 4)
""");

        await database.ExecuteSqlAsync(
            $$"""
INSERT INTO "Junk" ("Collection", "Reference", "Id")
VALUES('{ "DoB":"2000-01-01T00:00:00","Text":"junk" }', NULL, 1)
""");

        await database.ExecuteSqlAsync(
            $$"""
INSERT INTO "Junk" ("Collection", "Reference", "Id")
VALUES(NULL, '[{ "DoB":"2000-01-01T00:00:00","Text":"junk" }]', 2)
""");
    }

    public static Task Seed30028<THost>(DbContext context) where THost : IDatabaseHost, new()
        => InsertAsync<THost>(context, "Entities", ["Id", "Json"],
        [
            ["1", "{\"RootName\":\"e1\",\"Collection\":[{\"BranchName\":\"e1 c1\",\"Nested\":{\"LeafName\":\"e1 c1 l\"}},{\"BranchName\":\"e1 c2\",\"Nested\":{\"LeafName\":\"e1 c2 l\"}}],\"OptionalReference\":{\"BranchName\":\"e1 or\",\"Nested\":{\"LeafName\":\"e1 or l\"}},\"RequiredReference\":{\"BranchName\":\"e1 rr\",\"Nested\":{\"LeafName\":\"e1 rr l\"}}}"],
            ["2", "{\"RootName\":\"e2\",\"OptionalReference\":{\"BranchName\":\"e2 or\",\"Nested\":{\"LeafName\":\"e2 or l\"}},\"RequiredReference\":{\"BranchName\":\"e2 rr\",\"Nested\":{\"LeafName\":\"e2 rr l\"}}}"],
            ["3", "{\"RootName\":\"e3\",\"Collection\":[{\"BranchName\":\"e3 c1\",\"Nested\":{\"LeafName\":\"e3 c1 l\"}},{\"BranchName\":\"e3 c2\",\"Nested\":{\"LeafName\":\"e3 c2 l\"}}],\"RequiredReference\":{\"BranchName\":\"e3 rr\",\"Nested\":{\"LeafName\":\"e3 rr l\"}}}"],
            ["4", "{\"RootName\":\"e4\",\"Collection\":[{\"BranchName\":\"e4 c1\",\"Nested\":{\"LeafName\":\"e4 c1 l\"}},{\"BranchName\":\"e4 c2\",\"Nested\":{\"LeafName\":\"e4 c2 l\"}}],\"OptionalReference\":{\"BranchName\":\"e4 or\",\"Nested\":{\"LeafName\":\"e4 or l\"}}}"]
        ]);

    public static Task Seed33046<THost>(DbContext context) where THost : IDatabaseHost, new()
        => InsertAsync<THost>(context, "Reviews", ["Rounds", "Id"], [[
            "[{\"RoundNumber\":11,\"SubRounds\":[{\"SubRoundNumber\":111},{\"SubRoundNumber\":112}]}]", "1"
        ]]);

    public static Task SeedJunkInJson<THost>(DbContext context) where THost : IDatabaseHost, new()
        => InsertAsync<THost>(context, "Entities", ["Collection", "CollectionWithCtor", "Reference", "ReferenceWithCtor", "Id"], [[
            "[{\"JunkReference\":{\"Something\":\"SomeValue\"},\"Name\":\"c11\",\"JunkProperty1\":50,\"Number\":11.5,\"JunkCollection1\":[],\"JunkCollection2\":[{\"Foo\":\"junk value\"}],\"NestedCollection\":[{\"DoB\":\"2002-04-01T00:00:00\",\"DummyProp\":\"Dummy value\"},{\"DoB\":\"2002-04-02T00:00:00\",\"DummyReference\":{\"Foo\":5}}],\"NestedReference\":{\"DoB\":\"2002-03-01T00:00:00\"}},{\"Name\":\"c12\",\"Number\":12.5,\"NestedCollection\":[{\"DoB\":\"2002-06-01T00:00:00\"},{\"DoB\":\"2002-06-02T00:00:00\"}],\"NestedDummy\":59,\"NestedReference\":{\"DoB\":\"2002-05-01T00:00:00\"}}]",
            "[{\"MyBool\":true,\"Name\":\"c11 ctor\",\"JunkReference\":{\"Something\":\"SomeValue\",\"JunkCollection\":[{\"Foo\":\"junk value\"}]},\"NestedCollection\":[{\"DoB\":\"2002-08-01T00:00:00\"},{\"DoB\":\"2002-08-02T00:00:00\"}],\"NestedReference\":{\"DoB\":\"2002-07-01T00:00:00\"}},{\"MyBool\":false,\"Name\":\"c12 ctor\",\"NestedCollection\":[{\"DoB\":\"2002-10-01T00:00:00\"},{\"DoB\":\"2002-10-02T00:00:00\"}],\"JunkCollection\":[{\"Foo\":\"junk value\"}],\"NestedReference\":{\"DoB\":\"2002-09-01T00:00:00\"}}]",
            "{\"Name\":\"r1\",\"JunkCollection\":[{\"Foo\":\"junk value\"}],\"JunkReference\":{\"Something\":\"SomeValue\"},\"Number\":1.5,\"NestedCollection\":[{\"DoB\":\"2000-02-01T00:00:00\",\"JunkReference\":{\"Something\":\"SomeValue\"}},{\"DoB\":\"2000-02-02T00:00:00\"}],\"NestedReference\":{\"DoB\":\"2000-01-01T00:00:00\"}}",
            "{\"MyBool\":true,\"JunkCollection\":[{\"Foo\":\"junk value\"}],\"Name\":\"r1 ctor\",\"JunkReference\":{\"Something\":\"SomeValue\"},\"NestedCollection\":[{\"DoB\":\"2001-02-01T00:00:00\"},{\"DoB\":\"2001-02-02T00:00:00\"}],\"NestedReference\":{\"JunkCollection\":[{\"Foo\":\"junk value\"}],\"DoB\":\"2001-01-01T00:00:00\"}}",
            "1"
        ]]);

    public static Task SeedTrickyBuffering<THost>(DbContext context) where THost : IDatabaseHost, new()
        => InsertAsync<THost>(context, "Entities", ["Reference", "Id"], [[
            "{\"Name\":\"r1\",\"Number\":7,\"JunkReference\":{\"Something\":\"SomeValue\"},\"JunkCollection\":[{\"Foo\":\"junk value\"}],\"NestedReference\":{\"DoB\":\"2000-01-01T00:00:00\"},\"NestedCollection\":[{\"DoB\":\"2000-02-01T00:00:00\",\"JunkReference\":{\"Something\":\"SomeValue\"}},{\"DoB\":\"2000-02-02T00:00:00\"}]}", "1"
        ]]);

    public static Task SeedShadowProperties<THost>(DbContext context) where THost : IDatabaseHost, new()
        => InsertAsync<THost>(context, "Entities", ["Collection", "CollectionWithCtor", "Reference", "ReferenceWithCtor", "Id", "Name"], [[
            "[{\"Name\":\"e1_c1\",\"ShadowDouble\":5.5},{\"ShadowDouble\":20.5,\"Name\":\"e1_c2\"}]",
            "[{\"Name\":\"e1_c1 ctor\",\"ShadowNullableByte\":6},{\"ShadowNullableByte\":null,\"Name\":\"e1_c2 ctor\"}]",
            "{\"Name\":\"e1_r\",\"ShadowString\":\"Foo\"}", "{\"ShadowInt\":143,\"Name\":\"e1_r ctor\"}", "1", "e1"
        ]]);

    public static async Task SeedNotICollection<THost>(DbContext context) where THost : IDatabaseHost, new()
    {
        await InsertAsync<THost>(context, "Entities", ["Json", "Id"], [["{\"Collection\":[{\"Bar\":11,\"Foo\":\"c11\"},{\"Bar\":12,\"Foo\":\"c12\"},{\"Bar\":13,\"Foo\":\"c13\"}]}", "1"]]);
        await InsertAsync<THost>(context, "Entities", ["Json", "Id"], [["{\"Collection\":[{\"Bar\":21,\"Foo\":\"c21\"},{\"Bar\":22,\"Foo\":\"c22\"}]}", "2"]]);
    }

    public static Task SeedBadJsonProperties(DbContext context)
    {
        static string Branch(string text, bool duplicate = false, string property = "Text")
            => property == "null"
                ? $"{{null:\"{text}\",\"Text\":\"{text} nonnull\"}}"
                : duplicate
                    ? $"{{\"{property}\":\"{text}\",\"{property}\":\"{text} dupprop\"}}"
                    : $"{{\"{property}\":\"{text}\"}}";

        static string Root(string prefix, bool duplicateNavigations = false, bool duplicateScalars = false, string navigation = "NestedOptional", string scalar = "Text")
        {
            var optional = Branch($"{prefix} no", duplicateScalars, scalar);
            var required = Branch($"{prefix} nr", duplicateScalars, scalar);
            var collection = $"[{Branch($"{prefix} nc 1", duplicateScalars, scalar)},{Branch($"{prefix} nc 2", duplicateScalars, scalar)}]";
            if (navigation != "NestedOptional" && !duplicateNavigations)
            {
                var key = navigation == "null" ? "null" : $"\"{navigation}\"";
                return $"{{{key}:{optional},{key}:{required},{key}:{collection}}}";
            }

            if (duplicateNavigations)
            {
                return $"{{\"{navigation}\":{optional},\"{navigation}\":{{\"{scalar}\":\"{prefix} no dupnav\"}},\"NestedRequired\":{required},\"NestedRequired\":{{\"{scalar}\":\"{prefix} nr dupnav\"}},\"NestedCollection\":{collection},\"NestedCollection\":[{{\"{scalar}\":\"{prefix} nc 1 dupnav\"}},{{\"{scalar}\":\"{prefix} nc 2 dupnav\"}}]}}";
            }

            return $"{{\"NestedOptional\":{optional},\"NestedRequired\":{required},\"NestedCollection\":{collection}}}";
        }

        static string Collection(string prefix, bool duplicateNavigations = false, bool duplicateScalars = false, string navigation = "NestedOptional", string scalar = "Text")
            => $"[{Root(prefix + " 1", duplicateNavigations, duplicateScalars, navigation, scalar)},{Root(prefix + " 2", duplicateNavigations, duplicateScalars, navigation, scalar)}]";

        var rows = new List<(int Id, string Scenario, string Optional, string Required, string Collection)>
        {
            (1, "baseline", Root("or"), Root("rr"), Collection("c")),
            (2, "duplicated navigations", Root("or", duplicateNavigations: true), Root("rr", duplicateNavigations: true), Collection("c", duplicateNavigations: true)),
            (3, "duplicated scalars", Root("or", duplicateScalars: true), Root("rr", duplicateScalars: true), Collection("c", duplicateScalars: true)),
            (4, "empty navigation property names", Root("or", navigation: ""), Root("rr", navigation: ""), Collection("c", navigation: "")),
            (5, "empty scalar property names", Root("or", scalar: ""), Root("rr", scalar: ""), Collection("c", scalar: "")),
            (10, "null navigation property names", Root("or", navigation: "null"), Root("rr", navigation: "null"), Collection("c", navigation: "null")),
            (11, "null scalar property names", Root("or", scalar: "null"), Root("rr", scalar: "null"), Collection("c", scalar: "null"))
        };

        var sql = string.Join("\n", rows.Select(row =>
            $"INSERT INTO Entities (Id, Scenario, OptionalReference, RequiredReference, Collection) VALUES ({row.Id}, '{row.Scenario}', '{row.Optional}', '{row.Required}', '{row.Collection}');"));
        return context.Database.ExecuteSqlRawAsync(sql.Replace("{", "{{").Replace("}", "}}"));
    }

    private static Task InsertAsync<THost>(DbContext context, string table, string[] columns, string[][] rows)
        where THost : IDatabaseHost, new()
    {
        var host = new THost();
        var sql = $"INSERT INTO {Quote(host, table)} ({string.Join(", ", columns.Select(c => Quote(host, c)))}) VALUES "
            + string.Join(", ", rows.Select(row => "(" + string.Join(", ", row.Select(value =>
                decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _)
                    ? value
                    : host.Dialect.Sql.StringLiteral(value))) + ")"));
        // ExecuteSqlRaw uses composite-format processing even with no parameters;
        // JSON object braces therefore need escaping before it receives the SQL.
        return context.Database.ExecuteSqlRawAsync(sql.Replace("{", "{{").Replace("}", "}}"));
    }

    private static string Quote(IDatabaseHost host, string identifier)
        => host.Dialect.Sql.IdentifierQuotePrefix + identifier + host.Dialect.Sql.IdentifierQuoteSuffix;
}

using System.Reflection;
using Xunit.Sdk;

namespace pengdows.efcore.adonet.sqlite.Tests;

/// <summary>
/// Keeps the SQLite provider-owned upstream inventory tied to runnable local suites and records direct behavior tests.
/// Suite mappings remain inventory links, not claims of test-for-test parity.
/// </summary>
public sealed class SqliteUpstreamCoverageGateTests
{
    private const string InventoryFile = "upstream-tests/TESTS.tsv";
    private const string CoverageFile = "upstream-tests/sqlite-coverage.tsv";
    private const string TestPlanFile = "upstream-tests/sqlite-test-plan.tsv";

    private static readonly IReadOnlyDictionary<string, Type> TestAreas = new Dictionary<string, Type>(StringComparer.Ordinal)
    {
        ["collections-arrays"] = typeof(SqliteFunctionExecutionTests),
        ["connection"] = typeof(SqliteEntryPointTests),
        ["database-creation"] = typeof(SqliteDatabaseTests),
        ["design-time-codegen"] = typeof(SqliteUpstreamEntryPointTests),
        ["logging-diagnostics"] = typeof(SqliteEventIdTests),
        ["migrations-sql"] = typeof(SqliteMigrationsTests),
        ["model-conventions"] = typeof(SqliteModelValidatorTests),
        ["options-and-facade"] = typeof(SqliteUpstreamContextTests),
        ["other"] = typeof(SqliteConformanceTests),
        ["query-functions"] = typeof(SqliteFunctionTranslationTests),
        ["query-operators"] = typeof(SqliteSqlTests),
        ["raw-sql"] = typeof(SqliteDatabaseTests),
        ["scaffolding"] = typeof(SqliteSchemaReaderTests),
        ["spatial"] = typeof(SqliteSpatialTests),
        ["sql-literals"] = typeof(SqliteLiteralTests),
        ["type-mapping"] = typeof(Microsoft.EntityFrameworkCore.Sqlite.Tests.SqliteUpstreamValueGenerationTests),
        ["value-generation"] = typeof(Microsoft.EntityFrameworkCore.Sqlite.Tests.SqliteUpstreamValueGenerationTests)
    };

    [Fact]
    public void Every_active_upstream_sqlite_behavior_has_one_reviewed_local_mapping()
    {
        var upstream = ReadTsv(InventoryFile)
            .Where(row => row["implementation"] == "sqlite" && row["active"] == "yes")
            .ToArray();
        var expected = upstream.Select(row => row["behaviour"]).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var coverage = ReadTsv(CoverageFile).ToArray();
        var actual = coverage.Select(row => row["behavior"]).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(319, upstream.Length);
        Assert.Equal(276, expected.Length);
        Assert.Equal(expected, actual);
        Assert.All(coverage, row => Assert.Contains(row["status"], new[] { "suite-mapped", "behavior-tested", "test-failing" }));
        Assert.All(coverage, row => Assert.Equal(upstream.Count(test => test["behaviour"] == row["behavior"]), int.Parse(row["upstream_test_methods"])));
    }

    [Fact]
    public void Every_upstream_behavior_has_a_direct_local_test_before_parity_is_complete()
    {
        var plan = ReadTsv(TestPlanFile).ToArray();
        var pending = plan.Where(row => row["status"] != "behavior-tested").ToArray();

        Assert.Equal(276, plan.Length);
        Assert.Equal(319, plan.Sum(row => int.Parse(row["upstream_test_count"])));
        Assert.All(plan, row => Assert.False(string.IsNullOrWhiteSpace(row["target_test"])));
        Assert.True(
            pending.Length == 0,
            $"SQLite parity is incomplete: {pending.Length} behaviors still need direct tests.\n"
            + string.Join("\n", pending.Select(row => $"{row["behavior"]} -> {row["target_test"]}: {row["upstream_assertion_summary"]}")));
    }

    [Fact]
    public void The_test_plan_preserves_all_active_upstream_methods_and_summaries()
    {
        var upstream = ReadTsv(InventoryFile)
            .Where(row => row["implementation"] == "sqlite" && row["active"] == "yes")
            .ToArray();
        var plan = ReadTsv(TestPlanFile).ToArray();
        var planned = plan.SelectMany(row => row["upstream_tests"].Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(test => $"{row["behavior"]}\t{test}"))
            .Order(StringComparer.Ordinal).ToArray();
        var expected = upstream.Select(row => $"{row["behaviour"]}\t{row["test"]} [{row["where"]}]")
            .Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(expected, planned);
        Assert.All(plan, row => Assert.False(string.IsNullOrWhiteSpace(row["upstream_assertion_summary"])));
    }

    [Fact]
    public void Behavior_tested_rows_name_real_xunit_facts()
    {
        var coverage = ReadTsv(CoverageFile).Where(row => row["status"] == "behavior-tested").ToArray();

        Assert.NotEmpty(coverage);
        foreach (var row in coverage)
        {
            Assert.NotEmpty(row["local_test"]);
            foreach (var test in row["local_test"].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = test.Split('.', 2);
                Assert.Equal(2, parts.Length);
                var suite = typeof(SqliteUpstreamCoverageGateTests).Assembly.GetTypes().Single(type => type.Name == parts[0]);
                var method = suite.GetMethod(parts[1], BindingFlags.Public | BindingFlags.Instance);
                Assert.NotNull(method);
                Assert.Contains(method!.GetCustomAttributes<FactAttribute>(inherit: true), _ => true);
            }
        }
    }

    [Fact]
    public void Every_mapped_area_resolves_to_a_local_suite_with_executable_tests()
    {
        var coverage = ReadTsv(CoverageFile).ToArray();

        foreach (var row in coverage)
        {
            Assert.True(TestAreas.TryGetValue(row["area"], out var suite), $"Unmapped SQLite area '{row["area"]}'.");
            Assert.Equal(suite!.Name, row["test_class"]);
            Assert.Contains(
                suite.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .SelectMany(method => method.GetCustomAttributes<FactAttribute>(inherit: true)),
                _ => true);
        }
    }

    [Fact]
    public void All_upstream_base_test_behaviors_are_represented_by_direct_local_tests()
    {
        var plan = ReadTsv(TestPlanFile).ToArray();
        var mappedBehaviors = plan.Where(row => row["target_test"] != "").Select(row => row["behavior"]).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(276, mappedBehaviors.Count);
        Assert.All(plan, row => Assert.NotEqual("", row["target_test"]));
    }

    private static IEnumerable<Dictionary<string, string>> ReadTsv(string relativePath)
    {
        var path = Path.Combine(AppContext.BaseDirectory, relativePath);
        var lines = File.ReadLines(path).Where(line => !line.StartsWith('#') && !string.IsNullOrWhiteSpace(line)).ToArray();
        var headers = lines[0].Split('\t');
        foreach (var line in lines.Skip(1))
        {
            var values = line.Split('\t');
            Assert.Equal(headers.Length, values.Length);
            yield return headers.Zip(values).ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.Ordinal);
        }
    }
}

using System.Reflection;

namespace pengdows.efcore.adonet.mysql.Tests;

/// <summary>Keeps the Pomelo provider-owned behavior inventory visible and requires direct local evidence before parity is claimed.</summary>
public sealed class MySqlPomeloCoverageGateTests
{
    private const string InventoryFile = "upstream-tests/TESTS.tsv";
    private const string CoverageFile = "upstream-tests/mysql-pomelo-coverage.tsv";
    private const string PlanFile = "upstream-tests/mysql-pomelo-test-plan.tsv";

    [Fact]
    public void Every_active_pomelo_behavior_has_a_reviewed_coverage_row()
    {
        var inventory = Read(InventoryFile)
            .Where(row => row["implementation"] == "mysql-pomelo" && row["active"] == "yes")
            .ToArray();
        var expected = inventory.Select(row => row["behaviour"]).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var coverage = Read(CoverageFile).ToArray();
        var actual = coverage.Select(row => row["behavior"]).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(629, inventory.Length);
        Assert.Equal(526, expected.Length);
        Assert.Equal(expected, actual);
        Assert.All(coverage, row => Assert.Contains(row["status"], new[] { "behavior-tested", "test-needed", "not-applicable" }));
        Assert.All(coverage, row => Assert.Equal(inventory.Count(test => test["behaviour"] == row["behavior"]), int.Parse(row["upstream_test_methods"])));
    }

    [Fact]
    public void The_test_plan_preserves_each_upstream_method_and_behavior_summary()
    {
        var plan = Read(PlanFile).ToArray();
        var coverage = Read(CoverageFile).ToDictionary(row => row["behavior"], StringComparer.Ordinal);
        var upstream = Read(InventoryFile)
            .Where(row => row["implementation"] == "mysql-pomelo" && row["active"] == "yes")
            .ToArray();
        var planned = plan.SelectMany(row => row["upstream_tests"].Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(test => $"{row["behavior"]}\t{test}"))
            .Order(StringComparer.Ordinal).ToArray();
        var expected = upstream.Select(row => $"{row["behaviour"]}\t{row["test"]} [{row["where"]}]")
            .Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(526, plan.Length);
        Assert.Equal(expected, planned);
        Assert.All(plan, row => Assert.False(string.IsNullOrWhiteSpace(row["upstream_assertion_summary"])));
        Assert.All(plan, row => Assert.Equal(coverage[row["behavior"]]["status"], row["status"]));
    }

    [Fact]
    public void Behavior_tested_rows_resolve_to_real_local_facts()
    {
        var coverage = Read(CoverageFile).Where(row => row["status"] == "behavior-tested").ToArray();

        Assert.NotEmpty(coverage);
        foreach (var row in coverage)
        {
            Assert.NotEmpty(row["local_test"]);
            foreach (var test in row["local_test"].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = test.Split('.', 2);
                Assert.Equal(2, parts.Length);
                var suite = typeof(MySqlPomeloCoverageGateTests).Assembly.GetTypes().Single(type => type.Name == parts[0]);
                var method = suite.GetMethod(parts[1], BindingFlags.Public | BindingFlags.Instance);
                Assert.NotNull(method);
                Assert.Contains(method!.GetCustomAttributes<FactAttribute>(inherit: true), _ => true);
            }
        }
    }

    [Fact]
    public void Pomelo_parity_is_not_complete_while_behavior_rows_are_pending()
    {
        var pending = Read(PlanFile).Where(row => row["status"] == "test-needed").ToArray();

        Assert.True(
            pending.Length == 0,
            $"Pomelo parity is incomplete: {pending.Length} behavior groups still need direct tests. First gaps:\n"
            + string.Join("\n", pending.Take(30).Select(row => $"{row["behavior"]}: {row["upstream_assertion_summary"]}")));
    }

    private static IEnumerable<Dictionary<string, string>> Read(string relativePath)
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

using Microsoft.EntityFrameworkCore;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.duckdb.Tests;

public sealed class DuckDbFunctionsIntegrationTests(DuckDbFixture fixture) : IClassFixture<DuckDbFixture>
{
    [Fact]
    public async Task Split_part_executes_against_duckdb()
    {
        await using var context = fixture.CreateContext();
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var name = $"split-part-{Guid.NewGuid():N}:middle:tail";
        context.Blogs.Add(new Blog
        {
            Name = name,
            IsActive = true,
            Rating = 1m,
            CreatedAt = DateTime.UtcNow,
            ExternalId = Guid.NewGuid()
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var part = await context.Blogs
            .Where(blog => blog.Name == name)
            .Select(blog => EF.Functions.SplitPart(blog.Name, ":", 2))
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal("middle", part);
    }

    [Fact]
    public async Task Sample_standard_deviation_executes_for_grouped_rows()
    {
        await using var context = fixture.CreateContext();
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var name = $"stddev-{Guid.NewGuid():N}";
        context.Blogs.AddRange(
            Blog(name, 1m),
            Blog(name, 2m),
            Blog(name, 3m));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var deviation = await context.Blogs
            .Where(blog => blog.Name == name)
            .GroupBy(_ => 1)
            .Select(group => EF.Functions.StandardDeviationSample(group.Select(blog => blog.Rating)))
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(deviation);
        Assert.Equal(1d, deviation.Value, precision: 10);
    }

    [Fact]
    public async Task Regex_is_match_executes_against_duckdb()
    {
        await using var context = fixture.CreateContext();
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var name = $"regex-{Guid.NewGuid():N}-suffix";
        context.Blogs.Add(Blog(name, 1m));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var matches = await context.Blogs
            .Where(blog => blog.Name == name)
            .Select(blog => System.Text.RegularExpressions.Regex.IsMatch(blog.Name, "^regex-[a-f0-9]+-suffix$"))
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.True(matches);
    }

    [Fact]
    public async Task Guid_version_seven_is_generated_by_duckdb()
    {
        await using var context = fixture.CreateContext();
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var name = $"uuidv7-{Guid.NewGuid():N}";
        context.Blogs.Add(Blog(name, 1m));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var value = await context.Blogs
            .Where(blog => blog.Name == name)
            .Select(_ => Guid.CreateVersion7())
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal('7', value.ToString("N")[12]);
    }

    [Fact]
    public async Task Guid_version_four_is_generated_by_duckdb()
    {
        await using var context = fixture.CreateContext();
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var name = $"uuidv4-{Guid.NewGuid():N}";
        context.Blogs.Add(Blog(name, 1m));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var value = await context.Blogs
            .Where(blog => blog.Name == name)
            .Select(_ => Guid.NewGuid())
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal('4', value.ToString("N")[12]);
    }

    [Fact]
    public async Task Sample_standard_deviation_honors_filters_and_distinct()
    {
        await using var context = fixture.CreateContext();
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var name = $"stddev-cases-{Guid.NewGuid():N}";
        context.Blogs.AddRange(Blog(name, 1m), Blog(name, 2m), Blog(name, 4m));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var filtered = await context.Blogs
            .Where(blog => blog.Name == name)
            .GroupBy(_ => 1)
            .Select(group => EF.Functions.StandardDeviationSample(group.Where(blog => blog.Rating > 1m).Select(blog => blog.Rating)))
            .SingleAsync(TestContext.Current.CancellationToken);
        var distinct = await context.Blogs
            .Where(blog => blog.Name == name)
            .GroupBy(_ => 1)
            .Select(group => EF.Functions.StandardDeviationSample(group.Select(blog => blog.Rating).Distinct()))
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(filtered);
        Assert.NotNull(distinct);
        Assert.Equal(Math.Sqrt(2d), (double)filtered.Value, precision: 10);
        Assert.Equal(Math.Sqrt(7d / 3d), distinct.Value, precision: 10);
    }

    [Theory]
    [InlineData("GreaterThan", true)]
    [InlineData("LessThan", false)]
    [InlineData("GreaterThanOrEqual", true)]
    [InlineData("LessThanOrEqual", false)]
    public async Task Tuple_comparisons_execute_with_lexicographic_semantics(string operation, bool expected)
    {
        await using var context = fixture.CreateContext();
        var source = context.Database.SqlQuery<int>($"SELECT 1 AS \"Value\"");
        var query = operation switch
        {
            "GreaterThan" => source.Select(_ => EF.Functions.GreaterThan(ValueTuple.Create(30, "b"), ValueTuple.Create(30, "a"))),
            "LessThan" => source.Select(_ => EF.Functions.LessThan(ValueTuple.Create(30, "b"), ValueTuple.Create(30, "a"))),
            "GreaterThanOrEqual" => source.Select(_ => EF.Functions.GreaterThanOrEqual(ValueTuple.Create(30, "a"), ValueTuple.Create(30, "a"))),
            _ => source.Select(_ => EF.Functions.LessThanOrEqual(ValueTuple.Create(30, "b"), ValueTuple.Create(30, "a")))
        };
        Assert.Contains("(30, '", query.ToQueryString());
        var actual = await query.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(expected, actual);
    }

    private static Blog Blog(string name, decimal rating)
        => new()
        {
            Name = name,
            IsActive = true,
            Rating = rating,
            CreatedAt = DateTime.UtcNow,
            ExternalId = Guid.NewGuid()
        };
}

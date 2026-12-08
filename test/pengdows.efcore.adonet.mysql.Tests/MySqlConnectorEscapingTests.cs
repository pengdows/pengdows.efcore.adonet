using Microsoft.EntityFrameworkCore;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.mysql.Tests;

/// <summary>MySqlConnector parameter and SQL-literal escaping with apostrophes and backslashes against a real MySQL server.</summary>
public sealed class MySqlConnectorEscapingTests(MySqlFixture fixture) : IClassFixture<MySqlFixture>
{
    private static CancellationToken Ct
        => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Apostrophes_and_backslashes_round_trip_and_match_parameters_literals_and_contains()
    {
        var value = $"{Guid.NewGuid():N} path\\segment O'Brien";
        var id = Random.Shared.Next(1, int.MaxValue);

        await using (var write = fixture.CreateContext())
        {
            write.Blogs.Add(new Blog
            {
                Id = id,
                Name = value,
                IsActive = true,
                Rating = 1,
                CreatedAt = new DateTime(2026, 1, 1),
                ExternalId = Guid.NewGuid()
            });
            await write.SaveChangesAsync(Ct);
        }

        await using var read = fixture.CreateContext();
        Assert.Equal(value, await read.Blogs.Where(blog => blog.Id == id).Select(blog => blog.Name).SingleAsync(Ct));
        Assert.Equal(1, await read.Blogs.CountAsync(blog => blog.Id == id && blog.Name == value, Ct));
        Assert.Equal(1, await read.Blogs.CountAsync(blog => blog.Id == id && blog.Name == EF.Constant(value), Ct));
        Assert.Equal(1, await read.Blogs.CountAsync(blog => blog.Id == id && new[] { value, "absent" }.Contains(blog.Name), Ct));
    }
}

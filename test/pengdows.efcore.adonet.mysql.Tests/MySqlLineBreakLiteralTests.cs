using Microsoft.EntityFrameworkCore;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.mysql.Tests;

/// <summary>
///     A constant with line breaks in it, inlined into the SQL, matches the stored value exactly. Pomelo can write such a
///     literal as a <c>CHAR(13)</c>/<c>CHAR(10)</c> concatenation (its <c>DisableLineBreakToCharSubstition</c> turns that off);
///     this provider writes the characters themselves, so the observable result must be the same either way.
/// </summary>
public class MySqlLineBreakLiteralTests(MySqlFixture fixture) : IClassFixture<MySqlFixture>
{
    private static CancellationToken Ct
        => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_constant_with_crlf_and_lf_matches_the_row_stored_with_them()
    {
        await fixture.ResetAsync();
        const string text = "line one\r\nline two\nline three";
        var id = Random.Shared.Next(1, int.MaxValue);

        await using (var write = fixture.CreateContext())
        {
            write.Blogs.Add(new Blog { Id = id, Name = text, IsActive = true, Rating = 1, CreatedAt = new DateTime(2026, 1, 1), ExternalId = Guid.NewGuid() });
            await write.SaveChangesAsync(Ct);
        }

        await using var read = fixture.CreateContext();
        var matches = await read.Blogs.CountAsync(b => b.Id == id && b.Name == "line one\r\nline two\nline three", Ct);

        Assert.Equal(1, matches);
    }
}

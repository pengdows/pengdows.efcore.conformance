using Microsoft.EntityFrameworkCore;
using Xunit;

namespace pengdows.efcore.conformance.MySql.Behavior;

/// <summary>
///     A correlated <c>Take</c> inside <c>SelectMany</c>, which EF rewrites as a per-row subquery. Both providers in the matrix
///     translate it, so this is a result check against the in-memory graph, not a throws check. Expected values come from the
///     same graph the test builds in memory.
/// </summary>
public sealed class MySqlCorrelatedQueryBehaviourTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    ///     The server version decides the contract: LATERAL (needed for the correlated form) is available from 8.0.14. Below that,
    ///     the query must fail with <see cref="InvalidOperationException" /> rather than return rows.
    /// </summary>
    private static bool ServerSupportsLateral(string versionText)
    {
        var match = System.Text.RegularExpressions.Regex.Match(versionText, @"^\d+\.\d+\.\d+");
        return match.Success && Version.Parse(match.Value) >= new Version(8, 0, 14);
    }

    [Fact]
    public async Task A_correlated_take_inside_select_many_needs_lateral_support_and_fails_without_it()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        var version = await context.Database.SqlQueryRaw<string>("SELECT VERSION() AS Value").SingleAsync(Ct);
        await context.Children.ExecuteDeleteAsync(Ct);
        await context.Owners.ExecuteDeleteAsync(Ct);
        context.Owners.Add(new BehaviourOwner { Id = 710, Name = "one", Children = [new BehaviourChild { Id = 711, Label = "a" }] });
        await context.SaveChangesAsync(Ct);

        var query = context.Owners.AsNoTracking()
            .SelectMany(o => context.Children.Where(c => c.OwnerId == o.Id).OrderBy(c => c.Id).Take(1), (o, c) => new { OwnerId = o.Id, ChildId = c.Id });

        if (!ServerSupportsLateral(version))
        {
            await Assert.ThrowsAnyAsync<InvalidOperationException>(() => query.ToListAsync(Ct));
            return;
        }

        var translated = (await query.OrderBy(x => x.OwnerId).ToListAsync(Ct)).Select(x => (x.OwnerId, x.ChildId)).ToList();
        Assert.Equal([(710, 711)], translated);
    }

    [Fact]
    public async Task A_correlated_take_inside_select_many_agrees_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        var version = await context.Database.SqlQueryRaw<string>("SELECT VERSION() AS Value").SingleAsync(Ct);
        if (!ServerSupportsLateral(version))
        {
            return; // Below 8.0.14 the contract is the failure above; there are no rows to compare.
        }
        await context.Children.ExecuteDeleteAsync(Ct);
        await context.Owners.ExecuteDeleteAsync(Ct);
        context.Owners.AddRange(
            new BehaviourOwner { Id = 700, Name = "one", Children = [new BehaviourChild { Id = 701, Label = "a" }, new BehaviourChild { Id = 702, Label = "b" }] },
            new BehaviourOwner { Id = 703, Name = "two", Children = [new BehaviourChild { Id = 704, Label = "c" }] });
        await context.SaveChangesAsync(Ct);

        var owners = await context.Owners.AsNoTracking().Include(o => o.Children).OrderBy(o => o.Id).ToListAsync(Ct);
        var expected = owners.SelectMany(o => o.Children.OrderBy(c => c.Id).Take(1), (o, c) => (OwnerId: o.Id, ChildId: c.Id)).ToList();

        var translated = (await context.Owners.AsNoTracking()
            .SelectMany(o => context.Children.Where(c => c.OwnerId == o.Id).OrderBy(c => c.Id).Take(1), (o, c) => new { OwnerId = o.Id, ChildId = c.Id })
            .OrderBy(x => x.OwnerId)
            .ToListAsync(Ct)).Select(x => (x.OwnerId, x.ChildId)).ToList();

        Assert.Equal(expected, translated);
    }
}

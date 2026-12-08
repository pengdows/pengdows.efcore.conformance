using Microsoft.EntityFrameworkCore;
using Xunit;

namespace pengdows.efcore.conformance.MySql.Behavior;

/// <summary>
///     Relationship loading observed as results: eager Include, explicit collection loading, and a projected child count. The
///     expected values come from the in-memory graph built by the same test.
/// </summary>
public sealed class MySqlNavigationBehaviourTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task SeedAsync(BehaviourContext context)
    {
        await context.Children.ExecuteDeleteAsync(Ct);
        await context.Owners.ExecuteDeleteAsync(Ct);
        context.Owners.AddRange(
            new BehaviourOwner { Id = 600, Name = "one", Children = [new BehaviourChild { Id = 601, Label = "a" }, new BehaviourChild { Id = 602, Label = "b" }] },
            new BehaviourOwner { Id = 603, Name = "two", Children = [new BehaviourChild { Id = 604, Label = "c" }] },
            new BehaviourOwner { Id = 605, Name = "none" });
        await context.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task Include_loads_the_same_children_as_the_saved_graph()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context);

        var owners = await context.Owners.AsNoTracking().Include(o => o.Children).OrderBy(o => o.Id).ToListAsync(Ct);
        var shape = owners.Select(o => (o.Id, Children: string.Join(",", o.Children.Select(c => c.Id).OrderBy(i => i)))).ToList();

        Assert.Equal([(600, "601,602"), (603, "604"), (605, "")], shape);
    }

    [Fact]
    public async Task Explicit_collection_loading_fills_the_children_of_one_owner()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context);
        var owner = await context.Owners.SingleAsync(o => o.Id == 600, Ct);

        await context.Entry(owner).Collection(o => o.Children).LoadAsync(Ct);

        Assert.Equal([601, 602], owner.Children.Select(c => c.Id).OrderBy(i => i).ToList());
    }

    [Fact]
    public async Task A_projected_child_count_agrees_with_the_in_memory_graph()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context);

        var owners = await context.Owners.AsNoTracking().Include(o => o.Children).OrderBy(o => o.Id).ToListAsync(Ct);
        var expected = owners.Select(o => (o.Id, o.Children.Count)).ToList();

        var translated = (await context.Owners.AsNoTracking().OrderBy(o => o.Id)
            .Select(o => new { o.Id, Count = o.Children.Count() })
            .ToListAsync(Ct)).Select(x => (x.Id, x.Count)).ToList();

        Assert.Equal(expected, translated);
    }
}

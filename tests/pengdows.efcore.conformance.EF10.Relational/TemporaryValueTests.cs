using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class TemporaryValueTests
{
    [Fact]
    [BehavioralCoverage("EF10-FEAT-TEMPORARY-VALUE-FIXUP-ASYNC", "Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry.IsTemporary", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task GeneratedKeysAreTemporaryUntilSave_ThenDependentsReferenceTheStoredKeyAsync()
    {
        ProviderTestRuntime.RequireCapability("relational");
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
        var parent = new TemporaryParent { Name = $"Parent {Guid.NewGuid():N}" };
        var child = new TemporaryChild { Label = "Child" };
        parent.Children.Add(child);
        context.TemporaryParents.Add(parent);

        Assert.True(context.Entry(parent).Property(p => p.Id).IsTemporary);
        Assert.True(context.Entry(child).Property(c => c.Id).IsTemporary);

        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.False(context.Entry(parent).Property(p => p.Id).IsTemporary);
        Assert.False(context.Entry(child).Property(c => c.Id).IsTemporary);
        Assert.Equal(parent.Id, child.ParentId);

        await using var reader = ProviderTestRuntime.CreateContext();
        var stored = await reader.TemporaryParents.Include(p => p.Children)
            .SingleAsync(p => p.Id == parent.Id, TestContext.Current.CancellationToken);
        Assert.Equal(parent.Name, stored.Name);
        Assert.Equal("Child", Assert.Single(stored.Children).Label);
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-TEMPORARY-VALUE-FIXUP-SYNC", "Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry.IsTemporary", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges", "System.Linq.Queryable.Single")]
    public async Task GeneratedKeysAreTemporaryUntilSave_ThenDependentsReferenceTheStoredKey()
    {
        ProviderTestRuntime.RequireCapability("relational");
        using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
        var parent = new TemporaryParent { Name = $"Parent {Guid.NewGuid():N}" };
        var child = new TemporaryChild { Label = "Sync child" };
        parent.Children.Add(child);
        context.TemporaryParents.Add(parent);

        Assert.True(context.Entry(parent).Property(p => p.Id).IsTemporary);

        context.SaveChanges();

        Assert.False(context.Entry(parent).Property(p => p.Id).IsTemporary);
        Assert.Equal(parent.Id, child.ParentId);

        using var reader = ProviderTestRuntime.CreateContext();
        var storedChild = reader.TemporaryChildren.Single(c => c.Id == child.Id);
        Assert.Equal(parent.Id, storedChild.ParentId);
    }

}

internal sealed class TemporaryParent
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public List<TemporaryChild> Children { get; } = [];
}

internal sealed class TemporaryChild
{
    public int Id { get; set; }

    public int ParentId { get; set; }

    public string Label { get; set; } = "";
}

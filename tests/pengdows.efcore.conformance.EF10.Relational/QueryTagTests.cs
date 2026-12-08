using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class QueryTagTests
{
    [Fact]
    [BehavioralCoverage("EF10-FEAT-QUERY-TAG-ASYNC", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.TagWith", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task TaggedQuery_ReturnsSameRowsAndCarriesTagToTheCommandAsync()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var tag = $"ef10feat-query-tag-{Guid.NewGuid():N}";
        var interceptor = new CommandTextCapture();
        await using var context = ProviderTestRuntime.CreateContext(options => options.AddInterceptors(interceptor));
        await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
        var names = Enumerable.Range(0, 3).Select(i => $"{tag}-row-{i}").ToArray();
        context.TaggedRows.AddRange(names.Select(name => new TaggedRow { Id = Guid.NewGuid(), Name = name }));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var rows = await context.TaggedRows
            .TagWith(tag)
            .Where(row => row.Name.StartsWith(tag))
            .OrderBy(row => row.Name)
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(names, rows.Select(row => row.Name));
        Assert.Contains(interceptor.Commands, text => text.Contains(tag, StringComparison.Ordinal));
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-QUERY-TAG-SYNC", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.TagWith", "System.Linq.Queryable.ToList")]
    public async Task TaggedQuery_ReturnsSameRowsSynchronously()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var tag = $"ef10feat-query-tag-{Guid.NewGuid():N}";
        using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
        context.TaggedRows.Add(new TaggedRow { Id = Guid.NewGuid(), Name = tag });
        context.SaveChanges();

        var rows = context.TaggedRows.TagWith(tag).Where(row => row.Name == tag).ToList();

        Assert.Single(rows);
    }

    private sealed class CommandTextCapture : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];

        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            Commands.Add(command.CommandText);
            return result;
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }
}

internal sealed class TaggedRow
{
    public Guid Id { get; set; }

    public string Name { get; set; } = "";
}

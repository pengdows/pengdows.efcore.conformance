using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using pengdows.efcore.conformance.EF10.Relational;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Services;

/// <summary>A query tag's only trace is in the command text, which the black-box suite never reads.</summary>
[Collection(ServiceTestCollection.Name)]
public sealed class QueryTagCommandTextTests
{
    [Fact]
    public async Task A_query_tag_is_carried_in_the_command_text()
    {
        var tag = $"ef10feat-query-tag-{Guid.NewGuid():N}";
        var interceptor = new CommandTextCapture();
        await using var context = ProviderTestRuntime.CreateContext(options => options.AddInterceptors(interceptor));
        await ProviderTestRuntime.InitializeAsync(context, TestContext.Current.CancellationToken);

        _ = await context.TaggedRows.TagWith(tag).ToListAsync(TestContext.Current.CancellationToken);

        Assert.Contains(interceptor.Commands, text => text.Contains(tag, StringComparison.Ordinal));
    }

    private sealed class CommandTextCapture : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }
}

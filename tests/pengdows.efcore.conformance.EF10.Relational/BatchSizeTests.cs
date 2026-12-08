using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
public sealed class BatchSizeTests
{
    [Fact]
    [BehavioralCoverage("EF10-PERSIST-BATCH-THRESHOLD-SYNC", "Microsoft.EntityFrameworkCore.RelationalDbContextOptionsBuilder.MaxBatchSize", "Microsoft.EntityFrameworkCore.DbContextOptionsBuilder.AddInterceptors", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges")]
    public async Task SaveChanges_SynchronousInsertCommandsRespectBatchLimit()
    {
        var adapter = RequireBatchAdapter();
        await using (var schema = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(schema, TestContext.Current.CancellationToken);
        }

        var suffix = Guid.NewGuid().ToString("N");
        var interceptor = new BatchCommandInterceptor();
        var options = new DbContextOptionsBuilder<ConformanceDbContext>();
        adapter.ConfigureBatchSize(options, ProviderTestRuntime.ConnectionString, 2);
        options.AddInterceptors(interceptor);

        await using (var write = new ConformanceDbContext(options.Options))
        {
            for (var i = 0; i < 5; i++)
            {
                write.People.Add(new Person { Id = Guid.NewGuid(), Name = $"{suffix}-{i}", Age = 40 + i });
            }

            Assert.Equal(5, write.SaveChanges());
        }

        Assert.InRange(interceptor.Commands.Count, 3, 5);
        Assert.All(interceptor.Commands, command => Assert.InRange(CountInserts(command), 1, 2));
        Assert.Equal(5, interceptor.Commands.Sum(CountInserts));
        await using var verify = ProviderTestRuntime.CreateContext();
        Assert.Equal(5, await verify.People.CountAsync(person => person.Name.StartsWith(suffix), TestContext.Current.CancellationToken));
    }

    [Fact]
    [BehavioralCoverage("EF10-PERSIST-BATCH-THRESHOLD-ASYNC", "Microsoft.EntityFrameworkCore.RelationalDbContextOptionsBuilder.MaxBatchSize", "Microsoft.EntityFrameworkCore.DbContextOptionsBuilder.AddInterceptors", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync")]
    public async Task SaveChangesAsync_InsertCommandsRespectBatchLimit()
    {
        var adapter = RequireBatchAdapter();
        await using (var schema = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(schema, TestContext.Current.CancellationToken);
        }

        var suffix = Guid.NewGuid().ToString("N");
        var interceptor = new BatchCommandInterceptor();
        var options = new DbContextOptionsBuilder<ConformanceDbContext>();
        adapter.ConfigureBatchSize(options, ProviderTestRuntime.ConnectionString, 2);
        options.AddInterceptors(interceptor);

        await using (var write = new ConformanceDbContext(options.Options))
        {
            for (var i = 0; i < 5; i++)
            {
                write.People.Add(new Person { Id = Guid.NewGuid(), Name = $"{suffix}-{i}", Age = 50 + i });
            }

            Assert.Equal(5, await write.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        Assert.InRange(interceptor.Commands.Count, 3, 5);
        Assert.All(interceptor.Commands, command => Assert.InRange(CountInserts(command), 1, 2));
        Assert.Equal(5, interceptor.Commands.Sum(CountInserts));
        await using var verify = ProviderTestRuntime.CreateContext();
        Assert.Equal(5, await verify.People.CountAsync(person => person.Name.StartsWith(suffix), TestContext.Current.CancellationToken));
    }

    [Fact]
    [BehavioralCoverage("EF10-PERSIST-UPDATE-BATCH-THRESHOLD-SYNC", "Microsoft.EntityFrameworkCore.RelationalDbContextOptionsBuilder.MaxBatchSize", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges")]
    public async Task SaveChanges_SynchronousUpdateCommandsRespectBatchLimit()
    {
        var (suffix, adapter) = await SeedFiveAsync();
        var interceptor = new BatchCommandInterceptor();
        var options = CreateLimitedOptions(adapter, interceptor);
        await using (var update = new ConformanceDbContext(options.Options))
        {
            var people = update.People.Where(person => person.Name.StartsWith(suffix)).ToList();
            interceptor.Commands.Clear();
            foreach (var person in people)
            {
                person.Age++;
            }

            Assert.Equal(5, update.SaveChanges());
        }

        AssertBatchBound(interceptor.Commands, "UPDATE");
        await using var verify = ProviderTestRuntime.CreateContext();
        Assert.Equal(5, await verify.People.CountAsync(person => person.Name.StartsWith(suffix) && person.Age >= 70, TestContext.Current.CancellationToken));
    }

    [Fact]
    [BehavioralCoverage("EF10-PERSIST-UPDATE-BATCH-THRESHOLD-ASYNC", "Microsoft.EntityFrameworkCore.RelationalDbContextOptionsBuilder.MaxBatchSize", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync")]
    public async Task SaveChangesAsync_UpdateCommandsRespectBatchLimit()
    {
        var (suffix, adapter) = await SeedFiveAsync();
        var interceptor = new BatchCommandInterceptor();
        var options = CreateLimitedOptions(adapter, interceptor);
        await using (var update = new ConformanceDbContext(options.Options))
        {
            var people = await update.People.Where(person => person.Name.StartsWith(suffix)).ToListAsync(TestContext.Current.CancellationToken);
            interceptor.Commands.Clear();
            foreach (var person in people)
            {
                person.Age++;
            }

            Assert.Equal(5, await update.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        AssertBatchBound(interceptor.Commands, "UPDATE");
        await using var verify = ProviderTestRuntime.CreateContext();
        Assert.Equal(5, await verify.People.CountAsync(person => person.Name.StartsWith(suffix) && person.Age >= 70, TestContext.Current.CancellationToken));
    }

    [Fact]
    [BehavioralCoverage("EF10-PERSIST-DELETE-BATCH-THRESHOLD-SYNC", "Microsoft.EntityFrameworkCore.RelationalDbContextOptionsBuilder.MaxBatchSize", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges")]
    public async Task SaveChanges_SynchronousDeleteCommandsRespectBatchLimit()
    {
        var (suffix, adapter) = await SeedFiveAsync();
        var interceptor = new BatchCommandInterceptor();
        var options = CreateLimitedOptions(adapter, interceptor);
        await using (var delete = new ConformanceDbContext(options.Options))
        {
            var people = delete.People.Where(person => person.Name.StartsWith(suffix)).ToList();
            interceptor.Commands.Clear();
            delete.People.RemoveRange(people);
            Assert.Equal(5, delete.SaveChanges());
        }

        AssertBatchBound(interceptor.Commands, "DELETE FROM");
        await using var verify = ProviderTestRuntime.CreateContext();
        Assert.Equal(0, await verify.People.CountAsync(person => person.Name.StartsWith(suffix), TestContext.Current.CancellationToken));
    }

    [Fact]
    [BehavioralCoverage("EF10-PERSIST-DELETE-BATCH-THRESHOLD-ASYNC", "Microsoft.EntityFrameworkCore.RelationalDbContextOptionsBuilder.MaxBatchSize", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync")]
    public async Task SaveChangesAsync_DeleteCommandsRespectBatchLimit()
    {
        var (suffix, adapter) = await SeedFiveAsync();
        var interceptor = new BatchCommandInterceptor();
        var options = CreateLimitedOptions(adapter, interceptor);
        await using (var delete = new ConformanceDbContext(options.Options))
        {
            var people = await delete.People.Where(person => person.Name.StartsWith(suffix)).ToListAsync(TestContext.Current.CancellationToken);
            interceptor.Commands.Clear();
            delete.People.RemoveRange(people);
            Assert.Equal(5, await delete.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        AssertBatchBound(interceptor.Commands, "DELETE FROM");
        await using var verify = ProviderTestRuntime.CreateContext();
        Assert.Equal(0, await verify.People.CountAsync(person => person.Name.StartsWith(suffix), TestContext.Current.CancellationToken));
    }

    private static DbContextOptionsBuilder<ConformanceDbContext> CreateLimitedOptions(IBatchSizeTestAdapter adapter, BatchCommandInterceptor interceptor)
    {
        var options = new DbContextOptionsBuilder<ConformanceDbContext>();
        adapter.ConfigureBatchSize(options, ProviderTestRuntime.ConnectionString, 2);
        options.AddInterceptors(interceptor);
        return options;
    }

    private static async Task<(string Suffix, IBatchSizeTestAdapter Adapter)> SeedFiveAsync()
    {
        var adapter = RequireBatchAdapter();
        var suffix = Guid.NewGuid().ToString("N");
        await using var seed = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.InitializeAsync(seed, TestContext.Current.CancellationToken);
        for (var i = 0; i < 5; i++)
        {
            seed.People.Add(new Person { Id = Guid.NewGuid(), Name = $"{suffix}-{i}", Age = 70 + i });
        }

        await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        return (suffix, adapter);
    }

    private static void AssertBatchBound(IReadOnlyList<string> commands, string statementToken)
    {
        Assert.InRange(commands.Count, 3, 5);
        Assert.All(commands, command => Assert.InRange(CountStatements(command, statementToken), 1, 2));
        Assert.Equal(5, commands.Sum(command => CountStatements(command, statementToken)));
    }

    private static IBatchSizeTestAdapter RequireBatchAdapter()
    {
        var adapter = ProviderTestRuntime.Adapter as IBatchSizeTestAdapter;
        if (adapter is null)
        {
            Assert.Skip("This provider adapter does not expose a batch-size configuration hook.");
            return null!;
        }

        return adapter;
    }

    private static int CountInserts(string commandText) => CountStatements(commandText, "INSERT INTO");

    private static int CountStatements(string commandText, string statementToken) =>
        System.Text.RegularExpressions.Regex.Matches(commandText, statementToken, System.Text.RegularExpressions.RegexOptions.IgnoreCase).Count;

    private sealed class BatchCommandInterceptor : DbCommandInterceptor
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

        public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
        {
            Commands.Add(command.CommandText);
            return result;
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }
}

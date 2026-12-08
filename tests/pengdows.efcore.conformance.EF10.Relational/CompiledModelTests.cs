using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
public sealed class CompiledModelTests
{
    [Fact]
    [BehavioralCoverage("EF10-COMPILED-MODEL-USEMODEL-SYNC", "Microsoft.EntityFrameworkCore.DbContextOptionsBuilder.UseModel", "Microsoft.EntityFrameworkCore.DbContext.Model", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges", "System.Linq.Queryable.Single")]
    public async Task UseModel_ReusesRuntimeModelForSynchronousRoundTrip()
    {
        var id = Guid.NewGuid();
        await using var modelContext = ProviderTestRuntime.CreateContext();
        var model = modelContext.Model;
        await using (var schema = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(schema, TestContext.Current.CancellationToken);
        }

        var options = new DbContextOptionsBuilder<ConformanceDbContext>();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        options.UseModel(model);
        await using (var write = new ConformanceDbContext(options.Options))
        {
            write.People.Add(new Person { Id = id, Name = $"Compiled model {id:N}", Age = 37 });
            Assert.Equal(1, write.SaveChanges());
        }

        await using var verify = new ConformanceDbContext(options.Options);
        var person = verify.People.AsNoTracking().Single(item => item.Id == id);
        Assert.Equal(37, person.Age);
    }

    [Fact]
    [BehavioralCoverage("EF10-COMPILED-MODEL-USEMODEL-ASYNC", "Microsoft.EntityFrameworkCore.DbContextOptionsBuilder.UseModel", "Microsoft.EntityFrameworkCore.DbContext.Model", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task UseModel_ReusesRuntimeModelForAsynchronousRoundTrip()
    {
        var id = Guid.NewGuid();
        await using var modelContext = ProviderTestRuntime.CreateContext();
        var model = modelContext.Model;
        await using (var schema = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(schema, TestContext.Current.CancellationToken);
        }

        var options = new DbContextOptionsBuilder<ConformanceDbContext>();
        ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        options.UseModel(model);
        await using (var write = new ConformanceDbContext(options.Options))
        {
            write.People.Add(new Person { Id = id, Name = $"Compiled model {id:N}", Age = 38 });
            Assert.Equal(1, await write.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        await using var verify = new ConformanceDbContext(options.Options);
        var person = await verify.People.AsNoTracking().SingleAsync(item => item.Id == id, TestContext.Current.CancellationToken);
        Assert.Equal(38, person.Age);
    }
}

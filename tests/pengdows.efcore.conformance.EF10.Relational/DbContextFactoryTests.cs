using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
public sealed class DbContextFactoryTests
{
    [Fact]
    [BehavioralCoverage("EF10-DBCONTEXT-DI-SYNC",
        "Microsoft.Extensions.DependencyInjection.IServiceCollection AddDbContext<TContextService, TContextImplementation>(Microsoft.Extensions.DependencyInjection.IServiceCollection serviceCollection, System.Action<Microsoft.EntityFrameworkCore.DbContextOptionsBuilder> optionsAction = null, Microsoft.Extensions.DependencyInjection.ServiceLifetime contextLifetime = Scoped, Microsoft.Extensions.DependencyInjection.ServiceLifetime optionsLifetime = Scoped) where TContextImplementation : Microsoft.EntityFrameworkCore.DbContext, TContextService",
        "Microsoft.Extensions.DependencyInjection.IServiceCollection AddDbContext<TContextService, TContextImplementation>(Microsoft.Extensions.DependencyInjection.IServiceCollection serviceCollection, Microsoft.Extensions.DependencyInjection.ServiceLifetime contextLifetime, Microsoft.Extensions.DependencyInjection.ServiceLifetime optionsLifetime = Scoped) where TContextService : class where TContextImplementation : Microsoft.EntityFrameworkCore.DbContext, TContextService",
        "Microsoft.Extensions.DependencyInjection.IServiceCollection AddDbContext<TContextService, TContextImplementation>(Microsoft.Extensions.DependencyInjection.IServiceCollection serviceCollection, System.Action<System.IServiceProvider, Microsoft.EntityFrameworkCore.DbContextOptionsBuilder> optionsAction, Microsoft.Extensions.DependencyInjection.ServiceLifetime contextLifetime = Scoped, Microsoft.Extensions.DependencyInjection.ServiceLifetime optionsLifetime = Scoped) where TContextImplementation : Microsoft.EntityFrameworkCore.DbContext, TContextService")]
    public void AddDbContext_ServiceImplementationOverloadsResolveService()
    {
        var optionsServices = new ServiceCollection();
        optionsServices.AddDbContext<IConformanceContext, ConformanceDbContext>(options =>
            ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString));
        using (var provider = optionsServices.BuildServiceProvider())
        using (var scope = provider.CreateScope())
        {
            Assert.IsType<ConformanceDbContext>(scope.ServiceProvider.GetRequiredService<IConformanceContext>());
        }

        var lifetimeServices = new ServiceCollection();
        lifetimeServices.AddDbContext<IConformanceContext, ConformanceDbContext>(ServiceLifetime.Transient);
        using (var provider = lifetimeServices.BuildServiceProvider())
        using (var scope = provider.CreateScope())
        {
            Assert.NotSame(
                scope.ServiceProvider.GetRequiredService<IConformanceContext>(),
                scope.ServiceProvider.GetRequiredService<IConformanceContext>());
        }

        var callbackServices = new ServiceCollection();
        callbackServices.AddDbContext<IConformanceContext, ConformanceDbContext>((serviceProvider, options) =>
        {
            Assert.NotNull(serviceProvider);
            ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        });
        using var callbackProvider = callbackServices.BuildServiceProvider();
        using var callbackScope = callbackProvider.CreateScope();
        Assert.IsType<ConformanceDbContext>(callbackScope.ServiceProvider.GetRequiredService<IConformanceContext>());
    }

    [Fact]
    [BehavioralCoverage("EF10-DBCONTEXT-DI-SYNC",
        "Microsoft.Extensions.DependencyInjection.IServiceCollection AddDbContext<TContext>(Microsoft.Extensions.DependencyInjection.IServiceCollection serviceCollection, System.Action<Microsoft.EntityFrameworkCore.DbContextOptionsBuilder> optionsAction = null, Microsoft.Extensions.DependencyInjection.ServiceLifetime contextLifetime = Scoped, Microsoft.Extensions.DependencyInjection.ServiceLifetime optionsLifetime = Scoped) where TContext : Microsoft.EntityFrameworkCore.DbContext",
        "Microsoft.Extensions.DependencyInjection.IServiceCollection AddDbContext<TContext>(Microsoft.Extensions.DependencyInjection.IServiceCollection serviceCollection, Microsoft.Extensions.DependencyInjection.ServiceLifetime contextLifetime, Microsoft.Extensions.DependencyInjection.ServiceLifetime optionsLifetime = Scoped) where TContext : Microsoft.EntityFrameworkCore.DbContext",
        "Microsoft.Extensions.DependencyInjection.IServiceCollection AddDbContext<TContext>(Microsoft.Extensions.DependencyInjection.IServiceCollection serviceCollection, System.Action<System.IServiceProvider, Microsoft.EntityFrameworkCore.DbContextOptionsBuilder> optionsAction, Microsoft.Extensions.DependencyInjection.ServiceLifetime contextLifetime = Scoped, Microsoft.Extensions.DependencyInjection.ServiceLifetime optionsLifetime = Scoped) where TContext : Microsoft.EntityFrameworkCore.DbContext")]
    public void AddDbContext_OverloadsResolveContextsAndHonorLifetimes()
    {
        var configuredServices = new ServiceCollection();
        configuredServices.AddDbContext<ConformanceDbContext>(options =>
            ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString));
        using (var provider = configuredServices.BuildServiceProvider())
        using (var scope = provider.CreateScope())
        {
            Assert.IsType<ConformanceDbContext>(scope.ServiceProvider.GetRequiredService<ConformanceDbContext>());
        }

        var lifetimeServices = new ServiceCollection();
        lifetimeServices.AddDbContext<ConformanceDbContext>(ServiceLifetime.Transient);
        using (var provider = lifetimeServices.BuildServiceProvider())
        using (var scope = provider.CreateScope())
        {
            Assert.NotSame(
                scope.ServiceProvider.GetRequiredService<ConformanceDbContext>(),
                scope.ServiceProvider.GetRequiredService<ConformanceDbContext>());
        }

        var serviceProviderCallbackServices = new ServiceCollection();
        serviceProviderCallbackServices.AddDbContext<ConformanceDbContext>((serviceProvider, options) =>
        {
            Assert.NotNull(serviceProvider);
            ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        });
        using var callbackProvider = serviceProviderCallbackServices.BuildServiceProvider();
        using var callbackScope = callbackProvider.CreateScope();
        Assert.IsType<ConformanceDbContext>(callbackScope.ServiceProvider.GetRequiredService<ConformanceDbContext>());
    }

    [Fact]
    [BehavioralCoverage("EF10-DBCONTEXT-FACTORY-SYNC",
        "Microsoft.Extensions.DependencyInjection.IServiceCollection AddDbContextFactory<TContext>(Microsoft.Extensions.DependencyInjection.IServiceCollection serviceCollection, System.Action<Microsoft.EntityFrameworkCore.DbContextOptionsBuilder> optionsAction = null, Microsoft.Extensions.DependencyInjection.ServiceLifetime lifetime = Singleton) where TContext : Microsoft.EntityFrameworkCore.DbContext",
        "Microsoft.Extensions.DependencyInjection.IServiceCollection AddDbContextFactory<TContext>(Microsoft.Extensions.DependencyInjection.IServiceCollection serviceCollection, System.Action<System.IServiceProvider, Microsoft.EntityFrameworkCore.DbContextOptionsBuilder> optionsAction, Microsoft.Extensions.DependencyInjection.ServiceLifetime lifetime = Singleton) where TContext : Microsoft.EntityFrameworkCore.DbContext",
        "Microsoft.Extensions.DependencyInjection.IServiceCollection AddDbContextFactory<TContext, TFactory>(Microsoft.Extensions.DependencyInjection.IServiceCollection serviceCollection, System.Action<Microsoft.EntityFrameworkCore.DbContextOptionsBuilder> optionsAction = null, Microsoft.Extensions.DependencyInjection.ServiceLifetime lifetime = Singleton) where TContext : Microsoft.EntityFrameworkCore.DbContext where TFactory : Microsoft.EntityFrameworkCore.IDbContextFactory<TContext>",
        "Microsoft.Extensions.DependencyInjection.IServiceCollection AddDbContextFactory<TContext, TFactory>(Microsoft.Extensions.DependencyInjection.IServiceCollection serviceCollection, System.Action<System.IServiceProvider, Microsoft.EntityFrameworkCore.DbContextOptionsBuilder> optionsAction, Microsoft.Extensions.DependencyInjection.ServiceLifetime lifetime = Singleton) where TContext : Microsoft.EntityFrameworkCore.DbContext where TFactory : Microsoft.EntityFrameworkCore.IDbContextFactory<TContext>")]
    public void AddDbContextFactory_OverloadsResolveFactories()
    {
        var optionsServices = new ServiceCollection();
        optionsServices.AddDbContextFactory<ConformanceDbContext>(options =>
            ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString), ServiceLifetime.Transient);
        using (var provider = optionsServices.BuildServiceProvider())
        {
            Assert.NotSame(
                provider.GetRequiredService<IDbContextFactory<ConformanceDbContext>>(),
                provider.GetRequiredService<IDbContextFactory<ConformanceDbContext>>());
        }

        var serviceProviderServices = new ServiceCollection();
        serviceProviderServices.AddDbContextFactory<ConformanceDbContext>((serviceProvider, options) =>
        {
            Assert.NotNull(serviceProvider);
            ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString);
        });
        using var serviceProvider = serviceProviderServices.BuildServiceProvider();
        using var context = serviceProvider.GetRequiredService<IDbContextFactory<ConformanceDbContext>>().CreateDbContext();
        Assert.NotNull(context.Model.FindEntityType(typeof(Person)));

        var customFactoryServices = new ServiceCollection();
        customFactoryServices.AddDbContextFactory<ConformanceDbContext, ConformanceContextFactory>(options =>
            ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString));
        using var customFactoryProvider = customFactoryServices.BuildServiceProvider();
        Assert.IsType<ConformanceContextFactory>(customFactoryProvider.GetRequiredService<IDbContextFactory<ConformanceDbContext>>());
    }

    [Fact]
    [BehavioralCoverage("EF10-DBCONTEXT-DI-SYNC", "Microsoft.Extensions.DependencyInjection.EntityFrameworkServiceCollectionExtensions.AddDbContext")]
    public async Task AddDbContext_ResolvesConfiguredContextFromScope()
    {
        var person = NewPerson("Synchronous DI context");
        var services = new ServiceCollection();
        services.AddDbContext<ConformanceDbContext>(options =>
            ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString));
        await using var serviceProvider = services.BuildServiceProvider();

        await using (var scope = serviceProvider.CreateAsyncScope())
        {
            var write = scope.ServiceProvider.GetRequiredService<ConformanceDbContext>();
            await ProviderTestRuntime.InitializeAsync(write, TestContext.Current.CancellationToken);
            write.People.Add(person);
            Assert.Equal(1, write.SaveChanges());
        }

        await using var verifyScope = serviceProvider.CreateAsyncScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<ConformanceDbContext>();
        var actual = verify.People.AsNoTracking().Single(item => item.Id == person.Id);
        Assert.Equal(person.Name, actual.Name);
        Assert.Equal(person.Age, actual.Age);
    }

    [Fact]
    [BehavioralCoverage("EF10-DBCONTEXT-DI-ASYNC", "Microsoft.Extensions.DependencyInjection.EntityFrameworkServiceCollectionExtensions.AddDbContext")]
    public async Task AddDbContext_ResolvesConfiguredContextFromScopeAsynchronously()
    {
        var person = NewPerson("Asynchronous DI context");
        var services = new ServiceCollection();
        services.AddDbContext<ConformanceDbContext>(options =>
            ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString));
        await using var serviceProvider = services.BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;

        await using (var scope = serviceProvider.CreateAsyncScope())
        {
            var write = scope.ServiceProvider.GetRequiredService<ConformanceDbContext>();
            await ProviderTestRuntime.InitializeAsync(write, cancellationToken);
            write.People.Add(person);
            Assert.Equal(1, await write.SaveChangesAsync(cancellationToken));
        }

        await using var verifyScope = serviceProvider.CreateAsyncScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<ConformanceDbContext>();
        var actual = await verify.People.AsNoTracking().SingleAsync(
            item => item.Id == person.Id,
            cancellationToken);
        Assert.Equal(person.Name, actual.Name);
        Assert.Equal(person.Age, actual.Age);
    }

    [Fact]
    [BehavioralCoverage("EF10-DBCONTEXT-FACTORY-SYNC", "Microsoft.Extensions.DependencyInjection.EntityFrameworkServiceCollectionExtensions.AddDbContextFactory", "Microsoft.EntityFrameworkCore.IDbContextFactory`1.CreateDbContext")]
    public async Task DbContextFactory_CreatesContextsThatShareConfiguredProviderSynchronously()
    {
        var person = NewPerson("Synchronous context factory");
        var services = new ServiceCollection();
        services.AddDbContextFactory<ConformanceDbContext>(options =>
            ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString));
        await using var serviceProvider = services.BuildServiceProvider();
        var factory = serviceProvider.GetRequiredService<IDbContextFactory<ConformanceDbContext>>();

        await using (var write = factory.CreateDbContext())
        {
            await ProviderTestRuntime.InitializeAsync(write, TestContext.Current.CancellationToken);
            write.People.Add(person);
            Assert.Equal(1, write.SaveChanges());
        }

        await using var verify = factory.CreateDbContext();
        var actual = verify.People.AsNoTracking().Single(item => item.Id == person.Id);
        Assert.Equal(person.Name, actual.Name);
        Assert.Equal(person.Age, actual.Age);
    }

    [Fact]
    [BehavioralCoverage("EF10-DBCONTEXT-FACTORY-ASYNC", "Microsoft.Extensions.DependencyInjection.EntityFrameworkServiceCollectionExtensions.AddDbContextFactory", "Microsoft.EntityFrameworkCore.IDbContextFactory`1.CreateDbContextAsync")]
    public async Task DbContextFactory_CreatesContextsThatShareConfiguredProviderAsynchronously()
    {
        var person = NewPerson("Asynchronous context factory");
        var services = new ServiceCollection();
        services.AddDbContextFactory<ConformanceDbContext>(options =>
            ProviderTestRuntime.Adapter.Configure(options, ProviderTestRuntime.ConnectionString));
        await using var serviceProvider = services.BuildServiceProvider();
        var factory = serviceProvider.GetRequiredService<IDbContextFactory<ConformanceDbContext>>();
        var cancellationToken = TestContext.Current.CancellationToken;

        await using (var write = await factory.CreateDbContextAsync(cancellationToken))
        {
            await ProviderTestRuntime.InitializeAsync(write, cancellationToken);
            write.People.Add(person);
            Assert.Equal(1, await write.SaveChangesAsync(cancellationToken));
        }

        await using var verify = await factory.CreateDbContextAsync(cancellationToken);
        var actual = await verify.People.AsNoTracking().SingleAsync(
            item => item.Id == person.Id,
            cancellationToken);
        Assert.Equal(person.Name, actual.Name);
        Assert.Equal(person.Age, actual.Age);
    }

    private static Person NewPerson(string name) => new()
    {
        Id = Guid.NewGuid(),
        Name = $"{name} {Guid.NewGuid():N}",
        Age = 44
    };
}

internal interface IConformanceContext { }

internal sealed class ConformanceContextFactory(DbContextOptions<ConformanceDbContext> options) : IDbContextFactory<ConformanceDbContext>
{
    public ConformanceDbContext CreateDbContext() => new(options);

    public Task<ConformanceDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(CreateDbContext());
    }
}

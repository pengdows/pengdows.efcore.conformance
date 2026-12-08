using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class AlternateKeyTests
{
    [Fact]
    [BehavioralCoverage("EF10-FEAT-ALTERNATE-KEY-UNIQUE-ASYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.KeyBuilder.HasAlternateKey", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync")]
    public async Task DuplicateAlternateKeyValue_IsRejectedAsync()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var code = $"ALT-{Guid.NewGuid():N}";
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
        context.AlternateKeyAccounts.Add(new AlternateKeyAccount { Id = Guid.NewGuid(), Code = code, Name = "First" });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        await using var duplicate = ProviderTestRuntime.CreateContext();
        duplicate.AlternateKeyAccounts.Add(new AlternateKeyAccount { Id = Guid.NewGuid(), Code = code, Name = "Second" });
        await Assert.ThrowsAsync<DbUpdateException>(() => duplicate.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-ALTERNATE-KEY-UNIQUE-SYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.KeyBuilder.HasAlternateKey", "Microsoft.EntityFrameworkCore.DbContext.SaveChanges")]
    public async Task DuplicateAlternateKeyValue_IsRejectedSynchronously()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var code = $"ALT-{Guid.NewGuid():N}";
        using (var context = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
            context.AlternateKeyAccounts.Add(new AlternateKeyAccount { Id = Guid.NewGuid(), Code = code, Name = "First" });
            context.SaveChanges();
        }

        using var duplicate = ProviderTestRuntime.CreateContext();
        duplicate.AlternateKeyAccounts.Add(new AlternateKeyAccount { Id = Guid.NewGuid(), Code = code, Name = "Second" });
        Assert.Throws<DbUpdateException>(() => duplicate.SaveChanges());
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-ALTERNATE-KEY-FOREIGN-KEY-ASYNC", "Microsoft.EntityFrameworkCore.Metadata.Builders.KeyBuilder.HasAlternateKey", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.Include", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task ForeignKeyToAlternateKey_ReferencesPrincipalByItsCode()
    {
        ProviderTestRuntime.RequireCapability("relational");
        var code = $"ALT-{Guid.NewGuid():N}";
        var invoiceId = Guid.NewGuid();
        await using (var context = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
            context.AlternateKeyAccounts.Add(new AlternateKeyAccount { Id = Guid.NewGuid(), Code = code, Name = "Referenced" });
            context.AlternateKeyInvoices.Add(new AlternateKeyInvoice { Id = invoiceId, AccountCode = code, Number = "INV-1" });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reader = ProviderTestRuntime.CreateContext();
        var invoice = await reader.AlternateKeyInvoices.Include(i => i.Account)
            .SingleAsync(i => i.Id == invoiceId, TestContext.Current.CancellationToken);
        Assert.Equal(code, invoice.Account!.Code);
        Assert.Equal("Referenced", invoice.Account.Name);
    }

    [Fact]
    [BehavioralCoverage("EF10-FEAT-ALTERNATE-KEY-FOREIGN-KEY-REJECTS-UNKNOWN", "Microsoft.EntityFrameworkCore.Metadata.Builders.KeyBuilder.HasAlternateKey", "Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync")]
    public async Task ForeignKeyToAlternateKey_RejectsUnknownPrincipalCode()
    {
        ProviderTestRuntime.RequireCapability("relational");
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.Adapter.InitializeDatabaseAsync(context, TestContext.Current.CancellationToken);
        context.AlternateKeyInvoices.Add(new AlternateKeyInvoice
        {
            Id = Guid.NewGuid(),
            AccountCode = $"MISSING-{Guid.NewGuid():N}",
            Number = "INV-ORPHAN"
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

}

internal sealed class AlternateKeyAccount
{
    public Guid Id { get; set; }

    public string Code { get; set; } = "";

    public string Name { get; set; } = "";

    public List<AlternateKeyInvoice> Invoices { get; } = [];
}

internal sealed class AlternateKeyInvoice
{
    public Guid Id { get; set; }

    public string AccountCode { get; set; } = "";

    public string Number { get; set; } = "";

    public AlternateKeyAccount? Account { get; set; }
}

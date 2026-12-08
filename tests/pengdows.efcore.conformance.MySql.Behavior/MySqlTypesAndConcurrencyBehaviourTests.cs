using Microsoft.EntityFrameworkCore;
using Xunit;

namespace pengdows.efcore.conformance.MySql.Behavior;

/// <summary>
///     A round trip of each common CLR type, and optimistic concurrency on a concurrency-token column. The concurrency test checks
///     the public outcome (a stale write throws), not the generated UPDATE text.
/// </summary>
public sealed class MySqlTypesAndConcurrencyBehaviourTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_common_clr_type_round_trips_exactly()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await context.Types.ExecuteDeleteAsync(Ct);
        var written = new BehaviourTypes
        {
            Id = 800,
            IntValue = int.MinValue,
            LongValue = long.MaxValue,
            ShortValue = short.MinValue,
            ByteValue = byte.MaxValue,
            BoolValue = true,
            DoubleValue = 1.25,
            FloatValue = 0.5f,
            DecimalValue = 1234.5678m,
            TextValue = "text ünïcödé",
            GuidValue = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e"),
            DateTimeValue = new DateTime(2026, 3, 4, 5, 6, 7, 890, DateTimeKind.Unspecified),
            DateOnlyValue = new DateOnly(2026, 3, 4),
            TimeOnlyValue = new TimeOnly(5, 6, 7),
            BinaryValue = [0x00, 0x7f, 0xff],
        };
        context.Types.Add(written);
        await context.SaveChangesAsync(Ct);

        await using var read = await BehaviourRuntime.OpenAsync(Ct);
        var stored = await read.Types.AsNoTracking().SingleAsync(t => t.Id == 800, Ct);

        Assert.Equal(written.IntValue, stored.IntValue);
        Assert.Equal(written.LongValue, stored.LongValue);
        Assert.Equal(written.ShortValue, stored.ShortValue);
        Assert.Equal(written.ByteValue, stored.ByteValue);
        Assert.Equal(written.BoolValue, stored.BoolValue);
        Assert.Equal(written.DoubleValue, stored.DoubleValue);
        Assert.Equal(written.FloatValue, stored.FloatValue);
        Assert.Equal(written.DecimalValue, stored.DecimalValue);
        Assert.Equal(written.TextValue, stored.TextValue);
        Assert.Equal(written.GuidValue, stored.GuidValue);
        Assert.Equal(written.DateTimeValue, stored.DateTimeValue);
        Assert.Equal(written.DateOnlyValue, stored.DateOnlyValue);
        Assert.Equal(written.TimeOnlyValue, stored.TimeOnlyValue);
        Assert.Equal(written.BinaryValue, stored.BinaryValue);
    }

    [Fact]
    public async Task A_stale_write_to_a_concurrency_token_throws_and_changes_nothing()
    {
        await using var seed = await BehaviourRuntime.OpenAsync(Ct);
        await seed.Versioned.ExecuteDeleteAsync(Ct);
        seed.Versioned.Add(new BehaviourVersioned { Id = 810, Label = "original", Version = 1 });
        await seed.SaveChangesAsync(Ct);

        await using var first = await BehaviourRuntime.OpenAsync(Ct);
        await using var second = await BehaviourRuntime.OpenAsync(Ct);
        var a = await first.Versioned.SingleAsync(v => v.Id == 810, Ct);
        var b = await second.Versioned.SingleAsync(v => v.Id == 810, Ct);

        // The application advances the token on each write; EF compares the original value in the WHERE clause.
        a.Label = "first writer";
        a.Version++;
        await first.SaveChangesAsync(Ct);
        b.Label = "second writer";
        b.Version++;

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(Ct));

        await using var verify = await BehaviourRuntime.OpenAsync(Ct);
        var label = await verify.Versioned.AsNoTracking().Where(v => v.Id == 810).Select(v => v.Label).SingleAsync(Ct);
        Assert.Equal("first writer", label);
    }
}

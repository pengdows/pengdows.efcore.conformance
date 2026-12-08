using Microsoft.EntityFrameworkCore;
using Xunit;

namespace pengdows.efcore.conformance.MySql.Behavior;

/// <summary>
///     Model-level behaviour observed through reads and writes: value converters, database default values, nested paging,
///     string overloads, and DateOnly and DateTimeOffset members used inside queries. Expectations come from in-memory evaluation.
/// </summary>
public sealed class MySqlModelBehaviourTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly DateTimeOffset Stamp = DateTimeOffset.Parse("2026-03-04T05:06:07+00:00");

    private static async Task SeedAsync(BehaviourContext context, params BehaviourEvent[] events)
    {
        await context.Events.ExecuteDeleteAsync(Ct);
        context.Events.AddRange(events);
        await context.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task A_converted_enum_round_trips_and_filters_by_its_value()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context,
            new BehaviourEvent { Id = 500, Stamp = Stamp, Born = new DateOnly(2026, 1, 1), Status = BehaviourStatus.Active },
            new BehaviourEvent { Id = 501, Stamp = Stamp, Born = new DateOnly(2026, 1, 1), Status = BehaviourStatus.Retired });

        var active = await context.Events.AsNoTracking().Where(e => e.Status == BehaviourStatus.Active).Select(e => e.Id).ToListAsync(Ct);
        var stored = await context.Events.AsNoTracking().Where(e => e.Id == 501).Select(e => e.Status).SingleAsync(Ct);

        Assert.Equal([500], active);
        Assert.Equal(BehaviourStatus.Retired, stored);
    }

    [Fact]
    public async Task A_null_converted_enum_is_stored_as_null()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, new BehaviourEvent { Id = 510, Stamp = Stamp, Born = new DateOnly(2026, 1, 1), Status = null });

        var nulls = await context.Events.AsNoTracking().Where(e => e.Status == null).Select(e => e.Id).ToListAsync(Ct);

        Assert.Equal([510], nulls);
    }

    [Fact]
    public async Task An_unset_property_with_a_database_default_takes_the_default()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, new BehaviourEvent { Id = 520, Stamp = Stamp, Born = new DateOnly(2026, 1, 1), Priority = null });

        // An integer default keeps the DDL valid on MySQL 5.7, where a parenthesised string default is rejected.
        var priority = await context.Events.AsNoTracking().Where(e => e.Id == 520).Select(e => e.Priority).SingleAsync(Ct);

        Assert.Equal(7, priority);
    }

    [Fact]
    public async Task Nested_skip_and_take_agree_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, Enumerable.Range(530, 12).Select(i => new BehaviourEvent { Id = i, Stamp = Stamp, Born = new DateOnly(2026, 1, 1), Text = $"t{i}" }).ToArray());

        var rows = await context.Events.AsNoTracking().OrderBy(e => e.Id).ToListAsync(Ct);
        var expected = rows.Skip(2).Take(6).Skip(1).Take(3).Select(e => e.Id).ToList();

        var translated = await context.Events.AsNoTracking().OrderBy(e => e.Id).Skip(2).Take(6).Skip(1).Take(3).Select(e => e.Id).ToListAsync(Ct);

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task DateOnly_to_date_time_with_a_time_agrees_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, new BehaviourEvent { Id = 540, Stamp = Stamp, Born = new DateOnly(2026, 3, 4), Text = "x" });
        var at = new TimeOnly(5, 6, 7);

        var expected = new DateOnly(2026, 3, 4).ToDateTime(at);
        var translated = await context.Events.AsNoTracking().Where(e => e.Id == 540).Select(e => e.Born.ToDateTime(at)).SingleAsync(Ct);

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task DateTimeOffset_DateTime_component_agrees_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, new BehaviourEvent { Id = 550, Stamp = Stamp, Born = new DateOnly(2026, 1, 1), Text = "x" });

        var expected = Stamp.DateTime;
        var translated = await context.Events.AsNoTracking().Where(e => e.Id == 550).Select(e => e.Stamp.DateTime).SingleAsync(Ct);

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task String_concat_over_an_array_and_string_join_agree_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, new BehaviourEvent { Id = 560, Stamp = Stamp, Born = new DateOnly(2026, 1, 1), Text = "left" });

        var expected = ("leftright", "left,right");
        var translated = await context.Events.AsNoTracking().Where(e => e.Id == 560)
            .Select(e => new { A = string.Concat(new[] { e.Text, "right" }), B = string.Join(",", new[] { e.Text, "right" }) })
            .SingleAsync(Ct);

        Assert.Equal(expected, (translated.A, translated.B));
    }
}

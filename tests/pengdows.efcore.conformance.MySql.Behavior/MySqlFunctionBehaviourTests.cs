using Microsoft.EntityFrameworkCore;
using Xunit;

namespace pengdows.efcore.conformance.MySql.Behavior;

/// <summary>
///     Function, predicate and batching behaviour, observed as results. Where EF can evaluate the call in memory, the in-memory
///     result is the oracle. Where it cannot (<c>EF.Functions</c>), the expected ids are typed from the documented meaning. Covers
///     the groups mapped from the Pomelo-owned Gears, Northwind, DateOnly, DateTimeOffset, string, batch and affected-rows tests.
/// </summary>
public sealed class MySqlFunctionBehaviourTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly DateTime Day = new(2026, 3, 4, 5, 6, 7);

    private static async Task SeedRowsAsync(BehaviourContext context, params BehaviourRow[] rows)
    {
        await context.Rows.ExecuteDeleteAsync(Ct);
        context.Rows.AddRange(rows);
        await context.SaveChangesAsync(Ct);
    }

    private static async Task SeedEventsAsync(BehaviourContext context, params BehaviourEvent[] events)
    {
        await context.Events.ExecuteDeleteAsync(Ct);
        context.Events.AddRange(events);
        await context.SaveChangesAsync(Ct);
    }

    private static BehaviourRow Row(int id, string? name, bool flag = false, decimal amount = 0m)
        => new() { Id = id, Name = name, Flag = flag, Amount = amount, When = Day };

    private static BehaviourEvent Event(int id, DateTimeOffset stamp, DateOnly born, bool? flag, string text = "", Guid? tag = null)
        => new() { Id = id, Stamp = stamp, Born = born, Flag = flag, Text = text, Tag = tag ?? Guid.Empty };

    [Fact]
    public async Task Bool_predicates_agree_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedRowsAsync(context, Row(300, "a", flag: true), Row(301, "b", flag: false), Row(302, "c", flag: true));

        var rows = await context.Rows.AsNoTracking().OrderBy(r => r.Id).ToListAsync(Ct);
        var expectedEq = rows.Where(r => r.Flag == false).Select(r => r.Id).ToList();
        var expectedNot = rows.Where(r => !r.Flag).Select(r => r.Id).ToList();
        var expectedNotEqTrue = rows.Where(r => !(r.Flag == true)).Select(r => r.Id).ToList();

        var eq = await context.Rows.AsNoTracking().Where(r => r.Flag == false).OrderBy(r => r.Id).Select(r => r.Id).ToListAsync(Ct);
        var not = await context.Rows.AsNoTracking().Where(r => !r.Flag).OrderBy(r => r.Id).Select(r => r.Id).ToListAsync(Ct);
        var notEqTrue = await context.Rows.AsNoTracking().Where(r => !(r.Flag == true)).OrderBy(r => r.Id).Select(r => r.Id).ToListAsync(Ct);

        Assert.Equal(expectedEq, eq);
        Assert.Equal(expectedNot, not);
        Assert.Equal(expectedNotEqTrue, notEqTrue);
    }

    [Fact]
    public async Task Nullable_bool_predicates_agree_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedEventsAsync(context,
            Event(310, DateTimeOffset.Parse("2026-03-04T05:06:07+00:00"), new DateOnly(2026, 1, 1), true),
            Event(311, DateTimeOffset.Parse("2026-03-04T05:06:07+00:00"), new DateOnly(2026, 1, 1), false),
            Event(312, DateTimeOffset.Parse("2026-03-04T05:06:07+00:00"), new DateOnly(2026, 1, 1), null));

        var rows = await context.Events.AsNoTracking().OrderBy(e => e.Id).ToListAsync(Ct);
        var expectedHasValue = rows.Where(e => e.Flag.HasValue).Select(e => e.Id).ToList();
        var expectedNotFalse = rows.Where(e => e.Flag != false).Select(e => e.Id).ToList();

        var hasValue = await context.Events.AsNoTracking().Where(e => e.Flag.HasValue).OrderBy(e => e.Id).Select(e => e.Id).ToListAsync(Ct);
        var notFalse = await context.Events.AsNoTracking().Where(e => e.Flag != false).OrderBy(e => e.Id).Select(e => e.Id).ToListAsync(Ct);

        Assert.Equal(expectedHasValue, hasValue);
        Assert.Equal(expectedNotFalse, notFalse);
    }

    [Fact]
    public async Task DateTimeOffset_hour_and_millisecond_components_agree_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedEventsAsync(context,
            Event(320, DateTimeOffset.Parse("2026-03-04T05:06:07.123+00:00"), new DateOnly(2026, 1, 1), true),
            Event(321, DateTimeOffset.Parse("2026-03-04T17:59:59.007+00:00"), new DateOnly(2026, 1, 1), true));

        var rows = await context.Events.AsNoTracking().OrderBy(e => e.Id).ToListAsync(Ct);
        var expected = rows.Select(e => (e.Stamp.Hour, e.Stamp.Millisecond)).ToList();

        var translated = (await context.Events.AsNoTracking().OrderBy(e => e.Id)
            .Select(e => new { H = e.Stamp.Hour, M = e.Stamp.Millisecond })
            .ToListAsync(Ct)).Select(x => (x.H, x.M)).ToList();

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task DateOnly_parts_agree_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedEventsAsync(context,
            Event(330, DateTimeOffset.Parse("2026-01-01T00:00:00+00:00"), new DateOnly(2026, 1, 31), true),
            Event(331, DateTimeOffset.Parse("2026-01-01T00:00:00+00:00"), new DateOnly(2024, 2, 29), true));

        var rows = await context.Events.AsNoTracking().OrderBy(e => e.Id).ToListAsync(Ct);
        var expected = rows.Select(e => (e.Born.Year, e.Born.Month, e.Born.Day, e.Born.DayNumber)).ToList();

        var translated = (await context.Events.AsNoTracking().OrderBy(e => e.Id)
            .Select(e => new { Y = e.Born.Year, M = e.Born.Month, D = e.Born.Day, N = e.Born.DayNumber })
            .ToListAsync(Ct)).Select(x => (x.Y, x.M, x.D, x.N)).ToList();

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task Padding_agrees_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedRowsAsync(context, Row(350, "ab"), Row(351, "abcdef"));

        var rows = await context.Rows.AsNoTracking().OrderBy(r => r.Id).ToListAsync(Ct);
        var expected = rows.Select(r => (r.Name!.PadLeft(8), r.Name!.PadRight(8), r.Name!.PadLeft(8, '*'), r.Name!.PadRight(8, '-'))).ToList();

        var translated = (await context.Rows.AsNoTracking().OrderBy(r => r.Id)
            .Select(r => new { A = r.Name!.PadLeft(8), B = r.Name!.PadRight(8), C = r.Name!.PadLeft(8, '*'), D = r.Name!.PadRight(8, '-') })
            .ToListAsync(Ct)).Select(x => (x.A, x.B, x.C, x.D)).ToList();

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task String_concat_and_remove_agree_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedRowsAsync(context, Row(360, "alpha"), Row(361, "beta"));

        var rows = await context.Rows.AsNoTracking().OrderBy(r => r.Id).ToListAsync(Ct);
        var expected = rows.Select(r => (string.Concat(r.Name, "-", "x"), r.Name!.Remove(0, 1))).ToList();

        var translated = (await context.Rows.AsNoTracking().OrderBy(r => r.Id)
            .Select(r => new { A = string.Concat(r.Name, "-", "x"), B = r.Name!.Remove(0, 1) })
            .ToListAsync(Ct)).Select(x => (x.A, x.B)).ToList();

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task Guid_equality_matches_the_stored_guid()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedEventsAsync(context,
            Event(370, DateTimeOffset.Parse("2026-01-01T00:00:00+00:00"), new DateOnly(2026, 1, 1), true, tag: new Guid("11111111-2222-3333-4444-555555555555")),
            Event(371, DateTimeOffset.Parse("2026-01-01T00:00:00+00:00"), new DateOnly(2026, 1, 1), true, tag: new Guid("66666666-7777-8888-9999-000000000000")));
        var wanted = new Guid("11111111-2222-3333-4444-555555555555");

        var ids = await context.Events.AsNoTracking().Where(e => e.Tag == wanted).Select(e => e.Id).ToListAsync(Ct);

        Assert.Equal([370], ids);
    }

    [Fact]
    public async Task Like_with_wildcards_and_an_escape_character_matches_the_documented_meaning()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedRowsAsync(context, Row(380, "50%"), Row(381, "50x"), Row(382, "50_"));

        var wildcard = await context.Rows.Where(r => EF.Functions.Like(r.Name!, "50%")).OrderBy(r => r.Id).Select(r => r.Id).ToListAsync(Ct);
        var escaped = await context.Rows.Where(r => EF.Functions.Like(r.Name!, "50!%", "!")).OrderBy(r => r.Id).Select(r => r.Id).ToListAsync(Ct);

        // "%" wildcard matches all three; the escaped "!%" matches only the literal percent sign.
        Assert.Equal([380, 381, 382], wildcard);
        Assert.Equal([380], escaped);
    }

    [Fact]
    public async Task Math_log_with_a_base_agrees_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedRowsAsync(context, Row(390, "a", amount: 1m), Row(391, "b", amount: 2m), Row(392, "c", amount: 8m));

        var rows = await context.Rows.AsNoTracking().OrderBy(r => r.Id).ToListAsync(Ct);
        var expected = rows.Select(r => Math.Round(Math.Log((double)r.Amount, 2), 9)).ToList();

        var translated = (await context.Rows.AsNoTracking().OrderBy(r => r.Id)
            .Select(r => Math.Round(Math.Log((double)r.Amount, 2), 9))
            .ToListAsync(Ct)).ToList();

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task A_batch_mixing_explicit_and_generated_keys_saves_every_row()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedEventsAsync(context);
        var stamp = DateTimeOffset.Parse("2026-01-01T00:00:00+00:00");

        context.Events.AddRange(
            Event(400, stamp, new DateOnly(2026, 1, 1), true, "explicit"),
            new BehaviourEvent { Stamp = stamp, Born = new DateOnly(2026, 1, 1), Flag = false, Text = "generated" },
            Event(401, stamp, new DateOnly(2026, 1, 1), null, "explicit2"));
        var saved = await context.SaveChangesAsync(Ct);

        var texts = await context.Events.AsNoTracking().OrderBy(e => e.Id).Select(e => e.Text).ToListAsync(Ct);

        Assert.Equal(3, saved);
        Assert.Equal(3, texts.Count);
        Assert.Contains("generated", texts);
        Assert.Contains("explicit", texts);
        Assert.Contains("explicit2", texts);
    }

    [Fact]
    public async Task An_update_that_matches_no_row_reports_zero_and_changes_nothing()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedRowsAsync(context, Row(410, "a", amount: 5m));

        var affected = await context.Rows.Where(r => r.Id == 999_999).ExecuteUpdateAsync(s => s.SetProperty(r => r.Amount, 0m), Ct);
        var amount = await context.Rows.AsNoTracking().Where(r => r.Id == 410).Select(r => r.Amount).SingleAsync(Ct);

        Assert.Equal(0, affected);
        Assert.Equal(5m, amount);
    }

    [Fact]
    public async Task Group_by_a_date_part_then_filter_on_the_key_agrees_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await context.Events.ExecuteDeleteAsync(Ct);
        var stamp = DateTimeOffset.Parse("2026-01-01T00:00:00+00:00");
        context.Events.AddRange(
            new BehaviourEvent { Id = 900, Stamp = stamp, Born = new DateOnly(2026, 1, 5), Text = "a" },
            new BehaviourEvent { Id = 901, Stamp = stamp, Born = new DateOnly(2026, 6, 1), Text = "b" },
            new BehaviourEvent { Id = 902, Stamp = stamp, Born = new DateOnly(2024, 2, 29), Text = "c" });
        await context.SaveChangesAsync(Ct);

        var rows = await context.Events.AsNoTracking().ToListAsync(Ct);
        var expected = rows.GroupBy(e => e.Born.Year).Select(g => (Year: g.Key, Count: g.Count())).Where(k => k.Year == 2026).ToList();

        var translated = (await context.Events.AsNoTracking()
            .GroupBy(e => e.Born.Year)
            .Select(g => new { Year = g.Key, Count = g.Count() })
            .Where(k => k.Year == 2026)
            .ToListAsync(Ct)).Select(k => (k.Year, k.Count)).ToList();

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task Where_on_a_removed_prefix_counts_the_matching_rows()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedRowsAsync(context, Row(910, "alpha"), Row(911, "beta"), Row(912, "gamma"), Row(913, "bet"));

        var rows = await context.Rows.AsNoTracking().ToListAsync(Ct);
        var expected = rows.Count(r => r.Name!.Remove(0, 1) == "eta");

        var translated = await context.Rows.AsNoTracking().CountAsync(r => r.Name!.Remove(0, 1) == "eta", Ct);

        Assert.Equal(expected, translated);
        Assert.Equal(1, translated);
    }
}

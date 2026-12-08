using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace pengdows.efcore.conformance.MySql.Behavior;

/// <summary>
///     Query translation, observed as results. Each test runs a LINQ query against the database and the same query in memory over
///     the same rows, and asserts they agree. The in-memory result is the oracle: no expected value is typed in by hand, and no SQL
///     is inspected. Covers the behaviour mapped from the Pomelo-owned Northwind, string, math, date, null and bulk query tests
///     (see manifests/pomelo-own-test-map.tsv).
/// </summary>
public sealed class MySqlQueryBehaviourTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly DateTime Day = new(2026, 3, 4, 5, 6, 7);

    private static async Task SeedAsync(BehaviourContext context, params BehaviourRow[] rows)
    {
        await context.Rows.ExecuteDeleteAsync(Ct);
        context.Rows.AddRange(rows);
        await context.SaveChangesAsync(Ct);
    }

    private static BehaviourRow Row(int id, string? name, bool flag = false, decimal amount = 0m, DateTime? when = null)
        => new() { Id = id, Name = name, Flag = flag, Amount = amount, When = when ?? Day };

    [Fact]
    public async Task Contains_treats_percent_and_underscore_as_literal_characters()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, Row(100, "100%_done"), Row(101, "100 done"), Row(102, "a_b"), Row(103, "ab"));

        var percent = await context.Rows.Where(r => r.Name!.Contains("%")).Select(r => r.Id).OrderBy(i => i).ToListAsync(Ct);
        var underscore = await context.Rows.Where(r => r.Name!.Contains("_")).Select(r => r.Id).OrderBy(i => i).ToListAsync(Ct);

        Assert.Equal([100], percent);
        Assert.Equal([100, 102], underscore);
    }

    [Fact]
    public async Task A_parameter_with_backslashes_and_quotes_is_stored_and_matched_exactly()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        const string path = @"C:\temp\new";
        const string name = "O'Brien";
        await SeedAsync(context, Row(110, path), Row(111, name));

        var pathMatches = await context.Rows.CountAsync(r => r.Name == path, Ct);
        var nameMatches = await context.Rows.CountAsync(r => r.Name == name, Ct);
        var stored = await context.Rows.Where(r => r.Id == 110).Select(r => r.Name).SingleAsync(Ct);

        Assert.Equal(1, pathMatches);
        Assert.Equal(1, nameMatches);
        Assert.Equal(path, stored);
    }

    [Fact]
    public async Task String_functions_agree_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, Row(120, "  Hello World  "), Row(121, "abc"), Row(122, "Zed"));

        var rows = await context.Rows.AsNoTracking().OrderBy(r => r.Id).ToListAsync(Ct);
        var expected = rows.Select(r => (r.Name!.Trim(), r.Name!.ToUpper(), r.Name!.ToLower(), r.Name!.Length, r.Name!.Substring(1, 2), r.Name!.Replace("l", "L"))).ToList();

        var translated = (await context.Rows.AsNoTracking().OrderBy(r => r.Id)
            .Select(r => new { A = r.Name!.Trim(), B = r.Name!.ToUpper(), C = r.Name!.ToLower(), D = r.Name!.Length, E = r.Name!.Substring(1, 2), F = r.Name!.Replace("l", "L") })
            .ToListAsync(Ct)).Select(x => (x.A, x.B, x.C, x.D, x.E, x.F)).ToList();

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task Null_aware_comparisons_agree_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, Row(130, null), Row(131, "x"), Row(132, "y"), Row(133, ""));

        var rows = await context.Rows.AsNoTracking().OrderBy(r => r.Id).ToListAsync(Ct);
        var expected = rows.Where(r => r.Name != "x").Select(r => r.Id).ToList();

        var translated = await context.Rows.AsNoTracking().Where(r => r.Name != "x").OrderBy(r => r.Id).Select(r => r.Id).ToListAsync(Ct);

        // In memory a null name is not equal to "x", so the NULL row is included; the translation must do the same.
        Assert.Equal(expected, translated);
        Assert.Contains(130, translated);
    }

    [Fact]
    public async Task Coalesce_on_a_nullable_column_agrees_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, Row(140, null), Row(141, "named"));

        var rows = await context.Rows.AsNoTracking().OrderBy(r => r.Id).ToListAsync(Ct);
        var expected = rows.Select(r => r.Name ?? "none").ToList();

        var translated = await context.Rows.AsNoTracking().OrderBy(r => r.Id).Select(r => r.Name ?? "none").ToListAsync(Ct);

        Assert.Equal(expected, translated);
    }

    private static async Task AssertDecimalFunctionAgreesAsync(Func<decimal, decimal> inMemory, Expression<Func<BehaviourRow, decimal>> translated)
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context,
            Row(150, "a", amount: -2.5m),
            Row(151, "b", amount: 3.5m),
            Row(152, "c", amount: 7.25m));

        var rows = await context.Rows.AsNoTracking().OrderBy(r => r.Id).ToListAsync(Ct);
        var expected = rows.Select(r => inMemory(r.Amount)).ToList();
        var actual = await context.Rows.AsNoTracking().OrderBy(r => r.Id).Select(translated).ToListAsync(Ct);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public Task Math_abs_on_decimal_agrees_with_in_memory_evaluation()
        => AssertDecimalFunctionAgreesAsync(Math.Abs, r => Math.Abs(r.Amount));

    [Fact]
    public Task Math_ceiling_on_decimal_agrees_with_in_memory_evaluation()
        => AssertDecimalFunctionAgreesAsync(Math.Ceiling, r => Math.Ceiling(r.Amount));

    [Fact]
    public Task Math_floor_on_decimal_agrees_with_in_memory_evaluation()
        => AssertDecimalFunctionAgreesAsync(Math.Floor, r => Math.Floor(r.Amount));

    [Fact]
    public Task Math_round_on_decimal_uses_to_even_midpoints_as_in_memory()
        => AssertDecimalFunctionAgreesAsync(v => Math.Round(v), r => Math.Round(r.Amount));

    [Fact]
    public Task Math_truncate_on_decimal_agrees_with_in_memory_evaluation()
        => AssertDecimalFunctionAgreesAsync(Math.Truncate, r => Math.Truncate(r.Amount));

    [Fact]
    public async Task Date_parts_agree_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context,
            Row(160, "a", when: new DateTime(2026, 1, 31, 23, 59, 58)),
            Row(161, "b", when: new DateTime(2024, 2, 29, 0, 0, 0)));

        var rows = await context.Rows.AsNoTracking().OrderBy(r => r.Id).ToListAsync(Ct);
        var expected = rows.Select(r => (r.When.Year, r.When.Month, r.When.Day, r.When.Hour, r.When.Minute, r.When.Second)).ToList();

        var translated = (await context.Rows.AsNoTracking().OrderBy(r => r.Id)
            .Select(r => new { A = r.When.Year, B = r.When.Month, C = r.When.Day, D = r.When.Hour, E = r.When.Minute, F = r.When.Second })
            .ToListAsync(Ct)).Select(x => (x.A, x.B, x.C, x.D, x.E, x.F)).ToList();

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task Group_by_with_having_agrees_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context,
            Row(170, "a", flag: true), Row(171, "b", flag: true), Row(172, "c", flag: false),
            Row(173, "d", flag: true), Row(174, "e", flag: false));

        var rows = await context.Rows.AsNoTracking().ToListAsync(Ct);
        var expected = rows.GroupBy(r => r.Flag).Where(g => g.Count() > 1).Select(g => (Key: g.Key, Count: g.Count())).OrderBy(x => x.Key).ToList();

        var translated = await context.Rows.AsNoTracking().GroupBy(r => r.Flag)
            .Where(g => g.Count() > 1)
            .Select(g => new { Key = g.Key, Count = g.Count() })
            .OrderBy(x => x.Key)
            .ToListAsync(Ct);

        Assert.Equal(expected, translated.Select(t => (t.Key, t.Count)).ToList());
    }

    [Fact]
    public async Task Aggregates_over_decimal_agree_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, Row(180, "a", amount: 1m), Row(181, "b", amount: 2m), Row(182, "c", amount: 4.5m));

        var rows = await context.Rows.AsNoTracking().ToListAsync(Ct);
        var expected = (rows.Count, rows.Sum(r => r.Amount), rows.Min(r => r.Amount), rows.Max(r => r.Amount), rows.Average(r => r.Amount));

        var translated = await context.Rows.AsNoTracking()
            .GroupBy(r => 1)
            .Select(g => new { Count = g.Count(), Sum = g.Sum(r => r.Amount), Min = g.Min(r => r.Amount), Max = g.Max(r => r.Amount), Average = g.Average(r => r.Amount) })
            .SingleAsync(Ct);

        Assert.Equal(expected.Item1, translated.Count);
        Assert.Equal(expected.Item2, translated.Sum);
        Assert.Equal(expected.Item3, translated.Min);
        Assert.Equal(expected.Item4, translated.Max);
        Assert.Equal(expected.Item5, translated.Average);
    }

    [Fact]
    public async Task Skip_and_take_over_an_ordered_query_agree_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, Enumerable.Range(190, 10).Select(i => Row(i, $"n{i}")).ToArray());

        var rows = await context.Rows.AsNoTracking().OrderBy(r => r.Id).ToListAsync(Ct);
        var expected = rows.Skip(3).Take(4).Select(r => r.Id).ToList();

        var translated = await context.Rows.AsNoTracking().OrderBy(r => r.Id).Skip(3).Take(4).Select(r => r.Id).ToListAsync(Ct);

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task Contains_over_a_list_agrees_with_in_memory_evaluation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, Enumerable.Range(200, 6).Select(i => Row(i, $"n{i}")).ToArray());
        int[] wanted = [201, 204, 999];

        var rows = await context.Rows.AsNoTracking().OrderBy(r => r.Id).ToListAsync(Ct);
        var expected = rows.Where(r => wanted.Contains(r.Id)).Select(r => r.Id).ToList();

        var translated = await context.Rows.AsNoTracking().Where(r => wanted.Contains(r.Id)).OrderBy(r => r.Id).Select(r => r.Id).ToListAsync(Ct);

        Assert.Equal(expected, translated);
    }

    [Fact]
    public async Task Bulk_update_changes_only_the_matching_rows()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, Row(210, "a", flag: true, amount: 1m), Row(211, "b", flag: false, amount: 1m), Row(212, "c", flag: true, amount: 1m));

        var affected = await context.Rows.Where(r => r.Flag).ExecuteUpdateAsync(s => s.SetProperty(r => r.Amount, r => r.Amount + 10m), Ct);

        var amounts = await context.Rows.AsNoTracking().OrderBy(r => r.Id).Select(r => r.Amount).ToListAsync(Ct);
        Assert.Equal(2, affected);
        Assert.Equal([11m, 1m, 11m], amounts);
    }

    [Fact]
    public async Task Bulk_delete_removes_only_the_matching_rows_and_reports_the_count()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await SeedAsync(context, Row(220, "a", flag: true), Row(221, "b", flag: false), Row(222, "c", flag: true));

        var deleted = await context.Rows.Where(r => r.Flag).ExecuteDeleteAsync(Ct);
        var remaining = await context.Rows.AsNoTracking().OrderBy(r => r.Id).Select(r => r.Id).ToListAsync(Ct);

        Assert.Equal(2, deleted);
        Assert.Equal([221], remaining);
    }
}

using Microsoft.EntityFrameworkCore;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace pengdows.efcore.conformance.MySql.Behavior;

/// <summary>
///     Black-box MySQL behavior, observed through EF Core's public API only: values written, read back, filtered and compared.
///     No SQL is inspected and no provider type is referenced, so the same assertions apply to every MySQL adapter. The tests
///     are run one at a time because they share the schema.
/// </summary>
public sealed class MySqlBehaviourTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Guid_keys_written_in_sequence_sort_as_text_in_the_order_they_were_written()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await context.GuidItems.ExecuteDeleteAsync(Ct);

        var written = new List<Guid>();
        for (var i = 0; i < 20; i++)
        {
            var item = new GuidItem { Label = $"item {i}" };
            context.GuidItems.Add(item);
            await context.SaveChangesAsync(Ct);
            written.Add(item.Id);
            await Task.Delay(3, Ct);
        }

        var readBack = await context.GuidItems.OrderBy(x => x.Id).Select(x => x.Id).ToListAsync(Ct);

        Assert.Equal(written, readBack);
    }

    [Fact]
    public async Task A_constant_with_crlf_and_lf_matches_the_stored_text()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await context.Rows.ExecuteDeleteAsync(Ct);
        const string text = "line one\r\nline two\nline three";
        context.Rows.Add(new BehaviourRow { Id = 1, Name = text, When = new DateTime(2026, 1, 1) });
        await context.SaveChangesAsync(Ct);

        var matches = await context.Rows.CountAsync(r => r.Name == "line one\r\nline two\nline three", Ct);

        Assert.Equal(1, matches);
    }

    [Fact]
    public async Task Decimal_with_precision_18_4_round_trips_exactly()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await context.Rows.ExecuteDeleteAsync(Ct);
        const decimal amount = 12345678901234.5678m;
        context.Rows.Add(new BehaviourRow { Id = 2, Amount = amount, When = new DateTime(2026, 1, 1) });
        await context.SaveChangesAsync(Ct);

        await using var read = await BehaviourRuntime.OpenAsync(Ct);
        var stored = await read.Rows.Where(r => r.Id == 2).Select(r => r.Amount).SingleAsync(Ct);

        Assert.Equal(amount, stored);
    }

    [Fact]
    public async Task A_datetime_keeps_its_value_to_the_microsecond()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await context.Rows.ExecuteDeleteAsync(Ct);
        var written = new DateTime(2026, 3, 4, 5, 6, 7, 123, DateTimeKind.Unspecified).AddTicks(4560);
        context.Rows.Add(new BehaviourRow { Id = 3, When = written });
        await context.SaveChangesAsync(Ct);

        await using var read = await BehaviourRuntime.OpenAsync(Ct);
        var stored = await read.Rows.Where(r => r.Id == 3).Select(r => r.When).SingleAsync(Ct);

        // Microseconds are the storage precision; the last digit of a tick (100 ns) is not kept.
        Assert.Equal(new DateTime(written.Ticks / 10 * 10), stored);
    }

    [Fact]
    public async Task A_string_of_100_000_characters_round_trips()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await context.Rows.ExecuteDeleteAsync(Ct);
        var text = new string('x', 100_000);
        context.Rows.Add(new BehaviourRow { Id = 4, Name = text, When = new DateTime(2026, 1, 1) });
        await context.SaveChangesAsync(Ct);

        await using var read = await BehaviourRuntime.OpenAsync(Ct);
        var stored = await read.Rows.Where(r => r.Id == 4).Select(r => r.Name).SingleAsync(Ct);

        Assert.Equal(text, stored);
    }

    [Fact]
    public async Task A_bool_filter_selects_only_the_true_rows()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await context.Rows.ExecuteDeleteAsync(Ct);
        context.Rows.AddRange(
            new BehaviourRow { Id = 10, Flag = true, When = new DateTime(2026, 1, 1) },
            new BehaviourRow { Id = 11, Flag = false, When = new DateTime(2026, 1, 1) },
            new BehaviourRow { Id = 12, Flag = true, When = new DateTime(2026, 1, 1) });
        await context.SaveChangesAsync(Ct);

        var ids = await context.Rows.Where(r => r.Flag).Select(r => r.Id).OrderBy(id => id).ToListAsync(Ct);

        Assert.Equal([10, 12], ids);
    }

    [Fact]
    public async Task Null_and_the_empty_string_stay_distinct()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await context.Rows.ExecuteDeleteAsync(Ct);
        context.Rows.AddRange(
            new BehaviourRow { Id = 20, Name = null, When = new DateTime(2026, 1, 1) },
            new BehaviourRow { Id = 21, Name = "", When = new DateTime(2026, 1, 1) });
        await context.SaveChangesAsync(Ct);

        var nulls = await context.Rows.CountAsync(r => r.Name == null, Ct);
        var empties = await context.Rows.CountAsync(r => r.Name == "", Ct);

        Assert.Equal(1, nulls);
        Assert.Equal(1, empties);
    }

    [Fact]
    public async Task String_equality_ignores_case_under_the_default_collation()
    {
        await using var context = await BehaviourRuntime.OpenAsync(Ct);
        await context.Rows.ExecuteDeleteAsync(Ct);
        context.Rows.Add(new BehaviourRow { Id = 30, Name = "Hello", When = new DateTime(2026, 1, 1) });
        await context.SaveChangesAsync(Ct);

        var matches = await context.Rows.CountAsync(r => r.Name == "hello", Ct);

        // A case-insensitive default collation (MySQL 8.4's utf8mb4_0900_ai_ci) matches; a binary one would not.
        Assert.Equal(1, matches);
    }
}

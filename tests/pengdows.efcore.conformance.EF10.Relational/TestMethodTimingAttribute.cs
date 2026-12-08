using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Xunit.v3;

[assembly: pengdows.efcore.conformance.EF10.Relational.TestMethodTimingAttribute]

namespace pengdows.efcore.conformance.EF10.Relational;

/// <summary>Captures only the invoked test method body, after construction and before cleanup.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class TestMethodTimingAttribute : BeforeAfterTestAttribute
{
    private static readonly ConcurrentDictionary<string, ConcurrentQueue<double>> Timings = new(StringComparer.Ordinal);
    private static readonly AsyncLocal<Stopwatch?> CurrentStopwatch = new();

    public override void Before(MethodInfo methodUnderTest, IXunitTest test)
    {
        CurrentStopwatch.Value = Stopwatch.StartNew();
    }

    public override void After(MethodInfo methodUnderTest, IXunitTest test)
    {
        var stopwatch = CurrentStopwatch.Value;
        CurrentStopwatch.Value = null;
        if (stopwatch is null) return;
        stopwatch.Stop();
        var displayName = test.TestCase.TestCaseDisplayName;
        var elapsed = stopwatch.Elapsed.TotalMilliseconds;
        Timings.GetOrAdd(displayName, _ => new ConcurrentQueue<double>()).Enqueue(elapsed);
        var path = Environment.GetEnvironmentVariable("PENGDOWS_EFCORE_METHOD_TIMINGS_PATH");
        if (string.IsNullOrWhiteSpace(path)) return;
        lock (Timings)
        {
            var entries = Timings.SelectMany(pair => pair.Value.Select(value => new Entry(pair.Key, value))).ToArray();
            File.WriteAllText(path, JsonSerializer.Serialize(entries));
        }
    }

    public static double? Take(string displayName)
    {
        return Timings.TryGetValue(displayName, out var values) && values.TryDequeue(out var milliseconds)
            ? milliseconds
            : null;
    }

    private sealed record Entry(string DisplayName, double Milliseconds);
}

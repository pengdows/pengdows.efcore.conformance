using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

/// <summary>
/// Portable scalar functions, observed as query results. A provider that cannot translate a function must refuse it,
/// which the runner reports as untranslatable; returning different rows is a failure.
/// </summary>
[Collection(RelationalTestCollection.Name)]
[CapabilityRequirement("relational")]
public sealed class ScalarFunctionTests
{
    public static TheoryData<string> CaseNames => [.. ScalarFunctionCases.All.Keys];

    [Theory]
    [MemberData(nameof(CaseNames))]
    [BehavioralCoverage("EF10-QUERY-SCALAR-FUNCTION-SYNC", "System.Linq.Queryable.Where", "System.Linq.Enumerable.ToList")]
    public Task ScalarFunction_MatchesExpectedRowsSynchronously(string behaviour)
        => RunAsync(behaviour, (query, _) => Task.FromResult(query.ToList()));

    [Theory]
    [MemberData(nameof(CaseNames))]
    [BehavioralCoverage("EF10-QUERY-SCALAR-FUNCTION-ASYNC", "System.Linq.Queryable.Where")]
    public Task ScalarFunction_MatchesExpectedRowsAsynchronously(string behaviour)
        => RunAsync(behaviour, (query, cancellationToken) => query.ToListAsync(cancellationToken));

    private static async Task RunAsync(string behaviour, Func<IQueryable<object>, CancellationToken, Task<List<object>>> execute)
    {
        ProviderTestRuntime.RequireCapability("relational");
        var testCase = ScalarFunctionCases.All[behaviour];
        var cancellationToken = TestContext.Current.CancellationToken;
        var batch = Guid.NewGuid();
        var rows = ScalarFunctionCases.CreateRows(batch);
        await using (var writer = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(writer, cancellationToken);
            writer.FunctionProbes.AddRange(rows);
            Assert.Equal(rows.Count, await writer.SaveChangesAsync(cancellationToken));
        }

        await using var reader = ProviderTestRuntime.CreateContext();
        var actual = await execute(testCase.Query(reader.FunctionProbes.Where(row => row.Batch == batch)), cancellationToken);

        Assert.Equal(Sort(ScalarFunctionCaseTests.Expected(testCase, rows)), Sort(actual));
    }

    private static List<object> Sort(IEnumerable<object> values)
        => values.OrderBy(value => value.ToString(), StringComparer.Ordinal).ToList();
}

/// <summary>Checks the cases themselves; needs no provider.</summary>
[Trait("Category", "HarnessUnit")]
public sealed class ScalarFunctionCaseTests
{
    [Theory]
    [MemberData(nameof(ScalarFunctionTests.CaseNames), MemberType = typeof(ScalarFunctionTests))]
    public void Case_SelectsSomeRowsButNotAll(string behaviour)
    {
        var testCase = ScalarFunctionCases.All[behaviour];
        var rows = ScalarFunctionCases.CreateRows(Guid.NewGuid());
        var expected = Expected(testCase, rows);

        Assert.NotEmpty(expected);
        if (testCase.IsPredicate)
        {
            Assert.True(expected.Count < rows.Count, "The predicate matches every row, so a function that does nothing would pass.");
        }
    }

    /// <summary>Every upstream behavior marked ported has a case, and every case belongs to one.</summary>
    [Fact]
    public void Manifest_ListsExactlyThePortedBehaviours()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "pengdows.efcore.conformance.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        var ported = File.ReadLines(Path.Combine(directory.FullName, "manifests", "upstream-behaviours", "query-functions.tsv"))
            .Skip(1)
            .Select(line => line.Split('\t'))
            .Where(fields => fields[1] == "ported")
            .Select(fields => fields[0])
            .Order(StringComparer.Ordinal);
        var cases = ScalarFunctionCases.All.Keys
            .Select(name => name.Split('/')[0])
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

        Assert.Equal(ported, cases);
    }

    internal static IReadOnlyList<object> Expected(ScalarFunctionCase testCase, IReadOnlyList<FunctionProbe> rows)
        => testCase.Expected ?? testCase.Query(rows.AsQueryable()).ToList();
}

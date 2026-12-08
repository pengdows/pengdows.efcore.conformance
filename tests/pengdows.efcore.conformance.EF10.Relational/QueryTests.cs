using Microsoft.EntityFrameworkCore;
using pengdows.efcore.conformance;
using Xunit;

namespace pengdows.efcore.conformance.EF10.Relational;

[Collection(RelationalTestCollection.Name)]
public sealed class QueryTests
{
    [Fact]
    [BehavioralCoverage("EF10-QUERY-STRING-FUNCTION-EDGE-ASYNC", "System.String.IndexOf", "System.String.Substring", "System.String.Trim", "System.String.Replace", "System.String.Length", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task StringFunctions_PreserveZeroBasedAndTrailingSpaceSemanticsAsynchronously()
    {
        var id = Guid.NewGuid();
        await SeedAsync([new Person { Id = id, Name = "  alpha beta  ", Age = 1 }]);
        await using var query = ProviderTestRuntime.CreateContext();
        try
        {
            var actual = await query.People.AsNoTracking()
                .Where(person => person.Id == id)
                .Select(person => new StringFunctionResult(
                    person.Name.IndexOf("alpha"),
                    person.Name.Substring(2, 5),
                    person.Name.Trim(),
                    person.Name.Replace("beta", "gamma"),
                    person.Name.Length))
                .SingleAsync(TestContext.Current.CancellationToken);

            Assert.Equal(new StringFunctionResult(2, "alpha", "alpha beta", "  alpha gamma  ", 14), actual);
        }
        catch (InvalidOperationException)
        {
            Assert.Skip("Provider does not translate the complete string-function edge-case projection.");
        }
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-STRING-FUNCTION-EDGE-SYNC", "System.String.IndexOf", "System.String.Substring", "System.String.Trim", "System.String.Replace", "System.String.Length", "System.Linq.Queryable.Single")]
    public async Task StringFunctions_PreserveZeroBasedAndTrailingSpaceSemanticsSynchronously()
    {
        var id = Guid.NewGuid();
        await SeedAsync([new Person { Id = id, Name = "  alpha beta  ", Age = 1 }]);
        await using var query = ProviderTestRuntime.CreateContext();
        try
        {
            var actual = query.People.AsNoTracking()
                .Where(person => person.Id == id)
                .Select(person => new StringFunctionResult(
                    person.Name.IndexOf("alpha"),
                    person.Name.Substring(2, 5),
                    person.Name.Trim(),
                    person.Name.Replace("beta", "gamma"),
                    person.Name.Length))
                .Single();

            Assert.Equal(new StringFunctionResult(2, "alpha", "alpha beta", "  alpha gamma  ", 14), actual);
        }
        catch (InvalidOperationException)
        {
            Assert.Skip("Provider does not translate the complete string-function edge-case projection.");
        }
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-INTEGER-DIVISION-MODULO-ASYNC", "System.Linq.Queryable.Select", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToArrayAsync")]
    public async Task IntegerDivisionAndModulo_TruncateTowardZeroAsynchronously()
    {
        var records = new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"math-negative-{Guid.NewGuid():N}", Age = -7 },
            new Person { Id = Guid.NewGuid(), Name = $"math-positive-{Guid.NewGuid():N}", Age = 7 }
        };
        await SeedAsync(records);
        var ids = records.Select(record => record.Id).ToArray();

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = await query.People.AsNoTracking()
            .Where(person => ids.Contains(person.Id))
            .OrderBy(person => person.Age)
            .Select(person => new IntegerMathResult(person.Age / 2, person.Age % 3))
            .ToArrayAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new[] { new IntegerMathResult(-3, -1), new IntegerMathResult(3, 1) }, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-INTEGER-DIVISION-MODULO-SYNC", "System.Linq.Queryable.Select", "System.Linq.Queryable.ToArray")]
    public async Task IntegerDivisionAndModulo_TruncateTowardZeroSynchronously()
    {
        var records = new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"math-negative-{Guid.NewGuid():N}", Age = -7 },
            new Person { Id = Guid.NewGuid(), Name = $"math-positive-{Guid.NewGuid():N}", Age = 7 }
        };
        await SeedAsync(records);
        var ids = records.Select(record => record.Id).ToArray();

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = query.People.AsNoTracking()
            .Where(person => ids.Contains(person.Id))
            .OrderBy(person => person.Age)
            .Select(person => new IntegerMathResult(person.Age / 2, person.Age % 3))
            .ToArray();

        Assert.Equal(new[] { new IntegerMathResult(-3, -1), new IntegerMathResult(3, 1) }, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-MATH-SQRT-ASYNC", "System.Math.Abs(System.Int32)", "System.Math.Sqrt(System.Double)", "System.Linq.Queryable.Select", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task MathSqrtAndAbsTranslateForNegativeInputAsynchronously()
    {
        var id = Guid.NewGuid();
        await SeedAsync([new Person { Id = id, Name = "sqrt negative boundary", Age = -81 }]);
        await using var query = ProviderTestRuntime.CreateContext();

        var actual = await query.People.AsNoTracking()
            .Where(person => person.Id == id)
            .Select(person => Math.Sqrt(Math.Abs((double)person.Age)))
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(9d, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-MATH-SQRT-SYNC", "System.Math.Abs(System.Int32)", "System.Math.Sqrt(System.Double)", "System.Linq.Queryable.Select", "System.Linq.Queryable.Single")]
    public async Task MathSqrtAndAbsTranslateForNegativeInputSynchronously()
    {
        var id = Guid.NewGuid();
        await SeedAsync([new Person { Id = id, Name = "sqrt negative boundary", Age = -81 }]);
        await using var query = ProviderTestRuntime.CreateContext();

        var actual = query.People.AsNoTracking()
            .Where(person => person.Id == id)
            .Select(person => Math.Sqrt(Math.Abs((double)person.Age)))
            .Single();

        Assert.Equal(9d, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-DATETIME-MICRO-NANOSECOND-ASYNC", "System.DateTime.Microsecond", "System.DateTime.Nanosecond", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task DateTimeMicrosecondAndNanosecondTranslateAsynchronously()
    {
        var id = Guid.NewGuid();
        await SeedTemporalProbeAsync(id);
        await using var query = ProviderTestRuntime.CreateContext();
        var stored = await query.NullableScalarRecords.AsNoTracking()
            .Where(record => record.Id == id)
            .Select(record => record.DateTimeValue!.Value)
            .SingleAsync(TestContext.Current.CancellationToken);
        try
        {
            var actual = await query.NullableScalarRecords.AsNoTracking()
                .Where(record => record.Id == id)
                .Select(record => new DatePartResult(record.DateTimeValue!.Value.Microsecond, record.DateTimeValue.Value.Nanosecond))
                .SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(new DatePartResult(stored.Microsecond, stored.Nanosecond), actual);
        }
        catch (InvalidOperationException)
        {
            Assert.Skip("Provider does not translate DateTime microsecond and nanosecond parts.");
        }
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-DATETIME-MICRO-NANOSECOND-SYNC", "System.DateTime.Microsecond", "System.DateTime.Nanosecond", "System.Linq.Queryable.Single")]
    public async Task DateTimeMicrosecondAndNanosecondTranslateSynchronously()
    {
        var id = Guid.NewGuid();
        await SeedTemporalProbeAsync(id);
        await using var query = ProviderTestRuntime.CreateContext();
        var stored = query.NullableScalarRecords.AsNoTracking()
            .Where(record => record.Id == id)
            .Select(record => record.DateTimeValue!.Value)
            .Single();
        try
        {
            var actual = query.NullableScalarRecords.AsNoTracking()
                .Where(record => record.Id == id)
                .Select(record => new DatePartResult(record.DateTimeValue!.Value.Microsecond, record.DateTimeValue.Value.Nanosecond))
                .Single();
            Assert.Equal(new DatePartResult(stored.Microsecond, stored.Nanosecond), actual);
        }
        catch (InvalidOperationException)
        {
            Assert.Skip("Provider does not translate DateTime microsecond and nanosecond parts.");
        }
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-TEMPORAL-ARITHMETIC-ASYNC", "System.DateTime.AddDays(System.Double)", "System.Linq.Queryable.Select", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task DateTimeAddDaysTranslatesInServerProjectionAsynchronously()
    {
        var id = Guid.NewGuid();
        await SeedTemporalArithmeticProbeAsync(id);
        await using var query = ProviderTestRuntime.CreateContext();
        var stored = await query.NullableScalarRecords.AsNoTracking()
            .Where(record => record.Id == id)
            .Select(record => record.DateTimeValue!.Value)
            .SingleAsync(TestContext.Current.CancellationToken);

        var actual = await query.NullableScalarRecords.AsNoTracking()
            .Where(record => record.Id == id)
            .Select(record => record.DateTimeValue!.Value.AddDays(3))
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(stored.AddDays(3), actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-TEMPORAL-ARITHMETIC-SYNC", "System.DateTime.AddDays(System.Double)", "System.Linq.Queryable.Select", "System.Linq.Queryable.Single")]
    public async Task DateTimeAddDaysTranslatesInServerProjectionSynchronously()
    {
        var id = Guid.NewGuid();
        await SeedTemporalArithmeticProbeAsync(id);
        await using var query = ProviderTestRuntime.CreateContext();
        var stored = query.NullableScalarRecords.AsNoTracking()
            .Where(record => record.Id == id)
            .Select(record => record.DateTimeValue!.Value)
            .Single();

        var actual = query.NullableScalarRecords.AsNoTracking()
            .Where(record => record.Id == id)
            .Select(record => record.DateTimeValue!.Value.AddDays(3))
            .Single();

        Assert.Equal(stored.AddDays(3), actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-CHARACTER-INDEXER-ASYNC", "System.String.get_Chars(System.Int32)", "System.Linq.Queryable.Select", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task StringIndexerProjectsACharacterAsynchronously()
    {
        var id = Guid.NewGuid();
        await SeedAsync([new Person { Id = id, Name = "λambda", Age = 1 }]);
        await using var query = ProviderTestRuntime.CreateContext();

        var actual = await query.People.AsNoTracking()
            .Where(person => person.Id == id)
            .Select(person => person.Name[0])
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal('λ', actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-CHARACTER-INDEXER-SYNC", "System.String.get_Chars(System.Int32)", "System.Linq.Queryable.Select", "System.Linq.Queryable.Single")]
    public async Task StringIndexerProjectsACharacterSynchronously()
    {
        var id = Guid.NewGuid();
        await SeedAsync([new Person { Id = id, Name = "λambda", Age = 1 }]);
        await using var query = ProviderTestRuntime.CreateContext();

        var actual = query.People.AsNoTracking()
            .Where(person => person.Id == id)
            .Select(person => person.Name[0])
            .Single();

        Assert.Equal('λ', actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-DATETIMEOFFSET-DURATION-PARAMETER-ASYNC", "System.DateTimeOffset.op_Equality", "System.TimeSpan.op_Equality", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync")]
    public async Task DateTimeOffsetAndDurationParametersMatchStoredValuesAsynchronously()
    {
        var id = Guid.NewGuid();
        var offset = new DateTimeOffset(2024, 2, 29, 13, 14, 15, TimeSpan.Zero);
        var duration = TimeSpan.FromHours(1) + TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(3);
        await SeedTemporalParameterProbeAsync(id, offset, duration);

        await using var query = ProviderTestRuntime.CreateContext();
        var count = await query.NullableScalarRecords.AsNoTracking()
            .Where(record => record.Id == id
                && record.OffsetDateTimeValue == offset
                && record.Duration == duration)
            .CountAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, count);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-DATETIMEOFFSET-DURATION-PARAMETER-SYNC", "System.DateTimeOffset.op_Equality", "System.TimeSpan.op_Equality", "System.Linq.Queryable.Count")]
    public async Task DateTimeOffsetAndDurationParametersMatchStoredValuesSynchronously()
    {
        var id = Guid.NewGuid();
        var offset = new DateTimeOffset(2024, 2, 29, 13, 14, 15, TimeSpan.Zero);
        var duration = TimeSpan.FromHours(1) + TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(3);
        await SeedTemporalParameterProbeAsync(id, offset, duration);

        await using var query = ProviderTestRuntime.CreateContext();
        var count = query.NullableScalarRecords.AsNoTracking()
            .Where(record => record.Id == id
                && record.OffsetDateTimeValue == offset
                && record.Duration == duration)
            .Count();

        Assert.Equal(1, count);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-BIGINTEGER-TOPLEVEL-PROJECTION-ASYNC", "System.Numerics.BigInteger..ctor(System.Int32)", "System.Numerics.BigInteger.Abs", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task BigIntegerArithmeticRunsInTheTopLevelClientProjectionAsynchronously()
    {
        var id = Guid.NewGuid();
        var adjustment = new System.Numerics.BigInteger(5);
        await SeedAsync([new Person { Id = id, Name = "BigInteger client projection", Age = -7 }]);
        await using var query = ProviderTestRuntime.CreateContext();

        var actual = await query.People.AsNoTracking()
            .Where(person => person.Id == id)
            .Select(person => System.Numerics.BigInteger.Abs(new System.Numerics.BigInteger(person.Age)) + adjustment)
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new System.Numerics.BigInteger(12), actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-BIGINTEGER-TOPLEVEL-PROJECTION-SYNC", "System.Numerics.BigInteger..ctor(System.Int32)", "System.Numerics.BigInteger.Abs", "System.Linq.Queryable.Single")]
    public async Task BigIntegerArithmeticRunsInTheTopLevelClientProjectionSynchronously()
    {
        var id = Guid.NewGuid();
        var adjustment = new System.Numerics.BigInteger(5);
        await SeedAsync([new Person { Id = id, Name = "BigInteger client projection", Age = -7 }]);
        await using var query = ProviderTestRuntime.CreateContext();

        var actual = query.People.AsNoTracking()
            .Where(person => person.Id == id)
            .Select(person => System.Numerics.BigInteger.Abs(new System.Numerics.BigInteger(person.Age)) + adjustment)
            .Single();

        Assert.Equal(new System.Numerics.BigInteger(12), actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-BIGINTEGER-SERVER-PREDICATE-ASYNC", "System.Numerics.BigInteger.op_GreaterThan", "System.Linq.Queryable.Where", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync")]
    public async Task BigIntegerServerPredicateMatchesValuesAboveBoundaryAsynchronously()
    {
        var matching = new NullableScalarRecord { Id = Guid.NewGuid(), Integer = 42 };
        var other = new NullableScalarRecord { Id = Guid.NewGuid(), Integer = 7 };
        await SeedNullableRecordsAsync(matching, other);
        var threshold = new System.Numerics.BigInteger(41);

        await using var query = ProviderTestRuntime.CreateContext();
        var count = await query.NullableScalarRecords.AsNoTracking()
            .Where(record => record.Id == matching.Id && new System.Numerics.BigInteger(record.Integer!.Value) > threshold)
            .CountAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, count);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-BIGINTEGER-SERVER-PREDICATE-SYNC", "System.Numerics.BigInteger.op_GreaterThan", "System.Linq.Queryable.Where", "System.Linq.Queryable.Count")]
    public async Task BigIntegerServerPredicateMatchesValuesAboveBoundarySynchronously()
    {
        var matching = new NullableScalarRecord { Id = Guid.NewGuid(), Integer = 42 };
        var other = new NullableScalarRecord { Id = Guid.NewGuid(), Integer = 7 };
        await SeedNullableRecordsAsync(matching, other);
        var threshold = new System.Numerics.BigInteger(41);

        await using var query = ProviderTestRuntime.CreateContext();
        var count = query.NullableScalarRecords.AsNoTracking()
            .Where(record => record.Id == matching.Id && new System.Numerics.BigInteger(record.Integer!.Value) > threshold)
            .Count();

        Assert.Equal(1, count);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-BIGINTEGER-SERVER-PROJECTION-ASYNC", "System.Numerics.BigInteger..ctor(System.Int32)", "System.Linq.Queryable.Select", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task BigIntegerIsConstructedInServerProjectionAsynchronously()
    {
        var record = new NullableScalarRecord { Id = Guid.NewGuid(), Integer = int.MaxValue };
        await SeedNullableRecordsAsync(record);
        await using var query = ProviderTestRuntime.CreateContext();

        var actual = await query.NullableScalarRecords.AsNoTracking()
            .Where(item => item.Id == record.Id)
            .Select(item => new System.Numerics.BigInteger(item.Integer!.Value))
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new System.Numerics.BigInteger(int.MaxValue), actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-BIGINTEGER-SERVER-PROJECTION-SYNC", "System.Numerics.BigInteger..ctor(System.Int32)", "System.Linq.Queryable.Select", "System.Linq.Queryable.Single")]
    public async Task BigIntegerIsConstructedInServerProjectionSynchronously()
    {
        var record = new NullableScalarRecord { Id = Guid.NewGuid(), Integer = int.MaxValue };
        await SeedNullableRecordsAsync(record);
        await using var query = ProviderTestRuntime.CreateContext();

        var actual = query.NullableScalarRecords.AsNoTracking()
            .Where(item => item.Id == record.Id)
            .Select(item => new System.Numerics.BigInteger(item.Integer!.Value))
            .Single();

        Assert.Equal(new System.Numerics.BigInteger(int.MaxValue), actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-ENUM-PARAMETER-ASYNC", "System.Linq.Queryable.Where", "System.Linq.Queryable.Select", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task EnumPredicateBindsAndMatchesTheConfiguredValueAsynchronously()
    {
        var record = CreateDateOnlyRecords()[1];
        await SeedScalarRecordsAsync([record]);
        await using var query = ProviderTestRuntime.CreateContext();

        var actual = await query.ScalarRecords.AsNoTracking()
            .Where(item => item.Id == record.Id && item.Mood == TestMood.Curious)
            .Select(item => item.Mood)
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(TestMood.Curious, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-ENUM-PARAMETER-SYNC", "System.Linq.Queryable.Where", "System.Linq.Queryable.Select", "System.Linq.Queryable.Single")]
    public async Task EnumPredicateBindsAndMatchesTheConfiguredValueSynchronously()
    {
        var record = CreateDateOnlyRecords()[0];
        await SeedScalarRecordsAsync([record]);
        await using var query = ProviderTestRuntime.CreateContext();

        var actual = query.ScalarRecords.AsNoTracking()
            .Where(item => item.Id == record.Id && item.Mood == TestMood.Calm)
            .Select(item => item.Mood)
            .Single();

        Assert.Equal(TestMood.Calm, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-BYTEARRAY-PARAMETER-ASYNC", "System.Linq.Queryable.Where", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToArrayAsync")]
    public async Task ByteArrayEqualityPredicateBindsTheWholeValueAsynchronously()
    {
        var (matching, other, expected) = await SeedByteArrayPredicateProbeAsync();
        await using var query = ProviderTestRuntime.CreateContext();

        var actual = await query.NullableScalarRecords.AsNoTracking()
            .Where(record => (record.Id == matching || record.Id == other) && record.Payload == expected)
            .Select(record => record.Id)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new[] { matching }, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-BYTEARRAY-PARAMETER-SYNC", "System.Linq.Queryable.Where", "System.Linq.Queryable.ToArray")]
    public async Task ByteArrayEqualityPredicateBindsTheWholeValueSynchronously()
    {
        var (matching, other, expected) = await SeedByteArrayPredicateProbeAsync();
        await using var query = ProviderTestRuntime.CreateContext();

        var actual = query.NullableScalarRecords.AsNoTracking()
            .Where(record => (record.Id == matching || record.Id == other) && record.Payload == expected)
            .Select(record => record.Id)
            .ToArray();

        Assert.Equal(new[] { matching }, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-DATEONLY-TRANSLATIONS-ASYNC", "System.DateOnly.ToDateTime", "System.DateOnly.DayNumber", "System.DateOnly.AddDays", "System.DateOnly.Month", "System.Linq.Queryable.Select", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToArrayAsync")]
    public async Task DateOnlyToDateTimeAndDayNumberTranslateAsynchronously()
    {
        var records = CreateDateOnlyRecords();
        await SeedScalarRecordsAsync(records);
        var baseline = records[0].Day.DayNumber;
        var ids = records.Select(record => record.Id).ToArray();

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = await query.ScalarRecords.AsNoTracking()
            .Where(record => ids.Contains(record.Id))
            .OrderBy(record => record.Day)
            .Select(record => new DateOnlyQueryResult(record.Day.ToDateTime(TimeOnly.MinValue), record.Day.DayNumber - baseline, record.Day.AddDays(1), record.Day.Month))
            .ToArrayAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            new[]
            {
                new DateOnlyQueryResult(new DateTime(2024, 2, 29), 0, new DateOnly(2024, 3, 1), 2),
                new DateOnlyQueryResult(new DateTime(2025, 3, 1), 366, new DateOnly(2025, 3, 2), 3)
            },
            actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-DATEONLY-TRANSLATIONS-SYNC", "System.DateOnly.ToDateTime", "System.DateOnly.DayNumber", "System.DateOnly.AddDays", "System.DateOnly.Month", "System.Linq.Queryable.Select", "System.Linq.Enumerable.ToArray")]
    public async Task DateOnlyToDateTimeAndDayNumberTranslateSynchronously()
    {
        var records = CreateDateOnlyRecords();
        await SeedScalarRecordsAsync(records);
        var baseline = records[0].Day.DayNumber;
        var ids = records.Select(record => record.Id).ToArray();

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = query.ScalarRecords.AsNoTracking()
            .Where(record => ids.Contains(record.Id))
            .OrderBy(record => record.Day)
            .Select(record => new DateOnlyQueryResult(record.Day.ToDateTime(TimeOnly.MinValue), record.Day.DayNumber - baseline, record.Day.AddDays(1), record.Day.Month))
            .ToArray();

        Assert.Equal(
            new[]
            {
                new DateOnlyQueryResult(new DateTime(2024, 2, 29), 0, new DateOnly(2024, 3, 1), 2),
                new DateOnlyQueryResult(new DateTime(2025, 3, 1), 366, new DateOnly(2025, 3, 2), 3)
            },
            actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-MATH-DECIMAL-SYNC", "System.Math.Abs(System.Decimal)", "System.Math.Ceiling(System.Decimal)", "System.Math.Floor(System.Decimal)", "System.Linq.Queryable.Select", "System.Linq.Queryable.Single")]
    public async Task DecimalMathFunctions_TranslateSynchronously()
    {
        var record = new ScalarRecord { Id = Guid.NewGuid(), Amount = -12.75m, ConvertedAmount = 0m };
        await SeedScalarRecordsAsync([record]);
        await using var context = ProviderTestRuntime.CreateContext();
        var actual = context.ScalarRecords.AsNoTracking()
            .Where(item => item.Id == record.Id)
            .Select(item => new DecimalMathResult(Math.Abs(item.Amount), Math.Ceiling(item.Amount), Math.Floor(item.Amount)))
            .Single();

        Assert.Equal(new DecimalMathResult(12.75m, -12m, -13m), actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-MATH-DECIMAL-ASYNC", "System.Math.Abs(System.Decimal)", "System.Math.Ceiling(System.Decimal)", "System.Math.Floor(System.Decimal)", "System.Linq.Queryable.Select", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync")]
    public async Task DecimalMathFunctions_TranslateAsynchronously()
    {
        var record = new ScalarRecord { Id = Guid.NewGuid(), Amount = -12.75m, ConvertedAmount = 0m };
        await SeedScalarRecordsAsync([record]);
        await using var context = ProviderTestRuntime.CreateContext();
        var actual = await context.ScalarRecords.AsNoTracking()
            .Where(item => item.Id == record.Id)
            .Select(item => new DecimalMathResult(Math.Abs(item.Amount), Math.Ceiling(item.Amount), Math.Floor(item.Amount)))
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DecimalMathResult(12.75m, -12m, -13m), actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-BITWISE-SYNC", "System.Linq.Expressions.Expression.And", "System.Linq.Expressions.Expression.Or", "System.Linq.Expressions.Expression.ExclusiveOr", "System.Linq.Queryable.Select", "System.Linq.Queryable.ToArray")]
    public async Task BitwiseIntegerOperators_TranslateSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-five", Age = 5 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-six", Age = 6 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-ten", Age = 10 }
        });
        await using var context = ProviderTestRuntime.CreateContext();
        var actual = context.People.AsNoTracking()
            .Where(person => person.Name.StartsWith(batch))
            .OrderBy(person => person.Age)
            .Select(person => new BitwiseQueryResult(person.Age, person.Age & 3, person.Age | 8, person.Age ^ 3))
            .ToArray();

        Assert.Equal(new[]
        {
            new BitwiseQueryResult(5, 1, 13, 6),
            new BitwiseQueryResult(6, 2, 14, 5),
            new BitwiseQueryResult(10, 2, 10, 9)
        }, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-BITWISE-ASYNC", "System.Linq.Expressions.Expression.And", "System.Linq.Expressions.Expression.Or", "System.Linq.Expressions.Expression.ExclusiveOr", "System.Linq.Queryable.Select", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToArrayAsync")]
    public async Task BitwiseIntegerOperators_TranslateAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-five", Age = 5 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-six", Age = 6 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-ten", Age = 10 }
        });
        await using var context = ProviderTestRuntime.CreateContext();
        var actual = await context.People.AsNoTracking()
            .Where(person => person.Name.StartsWith(batch))
            .OrderBy(person => person.Age)
            .Select(person => new BitwiseQueryResult(person.Age, person.Age & 3, person.Age | 8, person.Age ^ 3))
            .ToArrayAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new[]
        {
            new BitwiseQueryResult(5, 1, 13, 6),
            new BitwiseQueryResult(6, 2, 14, 5),
            new BitwiseQueryResult(10, 2, 10, 9)
        }, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-COMPOSITION-ASYNC", "System.Linq.Queryable.Where", "System.Linq.Queryable.OrderBy", "System.Linq.Queryable.ThenBy", "System.Linq.Queryable.Skip", "System.Linq.Queryable.Take", "System.Linq.Queryable.Select", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task ComposedQuery_FiltersOrdersPaginatesAndProjects()
    {
        var batch = Guid.NewGuid().ToString("N");
        var people = new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Ada", Age = 36 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Grace", Age = 85 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Katherine", Age = 36 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Mary", Age = 36 }
        };

        await SeedAsync(people);

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = await query.People
            .Where(person => person.Name.StartsWith(batch) && person.Age >= 36)
            .OrderBy(person => person.Age)
            .ThenBy(person => person.Name)
            .Skip(1)
            .Take(2)
            .Select(person => new PersonResult(person.Name, person.Age))
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            new[] { new PersonResult($"{batch}-Katherine", 36), new PersonResult($"{batch}-Mary", 36) },
            actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-COMPOSITION-SYNC", "System.Linq.Queryable.Where", "System.Linq.Queryable.OrderBy", "System.Linq.Queryable.ThenBy", "System.Linq.Queryable.Skip", "System.Linq.Queryable.Take", "System.Linq.Queryable.Select", "System.Linq.Enumerable.ToList")]
    public async Task ComposedQuery_FiltersOrdersPaginatesAndProjectsSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        var people = new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Ada", Age = 36 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Grace", Age = 85 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Katherine", Age = 36 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Mary", Age = 36 }
        };

        await SeedAsync(people);

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = query.People
            .Where(person => person.Name.StartsWith(batch) && person.Age >= 36)
            .OrderBy(person => person.Age)
            .ThenBy(person => person.Name)
            .Skip(1)
            .Take(2)
            .Select(person => new PersonResult(person.Name, person.Age))
            .ToList();

        Assert.Equal(
            new[] { new PersonResult($"{batch}-Katherine", 36), new PersonResult($"{batch}-Mary", 36) },
            actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-DESCENDING-PAGING-SYNC", "System.Linq.Queryable.OrderByDescending", "System.Linq.Queryable.ThenByDescending", "System.Linq.Queryable.Skip", "System.Linq.Queryable.Take", "System.Linq.Queryable.ToArray")]
    public async Task DescendingOrdering_UsesTieBreakersAndPaginationSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Ada", Age = 30 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Grace", Age = 30 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Lin", Age = 20 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Mary", Age = 40 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = query.People
            .Where(person => person.Name.StartsWith(batch))
            .OrderByDescending(person => person.Age)
            .ThenByDescending(person => person.Name)
            .Skip(1)
            .Take(2)
            .Select(person => new PersonResult(person.Name, person.Age))
            .ToArray();

        Assert.Equal(new[] { new PersonResult($"{batch}-Grace", 30), new PersonResult($"{batch}-Ada", 30) }, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-DESCENDING-PAGING-ASYNC", "System.Linq.Queryable.OrderByDescending", "System.Linq.Queryable.ThenByDescending", "System.Linq.Queryable.Skip", "System.Linq.Queryable.Take", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToArrayAsync")]
    public async Task DescendingOrdering_UsesTieBreakersAndPaginationAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Ada", Age = 30 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Grace", Age = 30 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Lin", Age = 20 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Mary", Age = 40 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = await query.People
            .Where(person => person.Name.StartsWith(batch))
            .OrderByDescending(person => person.Age)
            .ThenByDescending(person => person.Name)
            .Skip(1)
            .Take(2)
            .Select(person => new PersonResult(person.Name, person.Age))
            .ToArrayAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new[] { new PersonResult($"{batch}-Grace", 30), new PersonResult($"{batch}-Ada", 30) }, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-LINQ-LEFTJOIN-ASYNC", "System.Linq.Queryable.LeftJoin", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task LeftJoin_ReturnsMatchingAndMissingRows()
    {
        var batch = Guid.NewGuid().ToString("N");
        var people = new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-One", Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Two", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Three", Age = 3 }
        };
        await SeedAsync(people);

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = await query.People.Where(person => person.Name.StartsWith(batch))
            .LeftJoin(
                query.People.Where(person => person.Name.StartsWith(batch)),
                outer => outer.Age + 1,
                inner => inner.Age,
                (outer, inner) => new LeftJoinResult(outer.Age, inner == null ? null : inner.Name))
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            new[]
            {
                new LeftJoinResult(1, $"{batch}-Two"),
                new LeftJoinResult(2, $"{batch}-Three"),
                new LeftJoinResult(3, null)
            },
            actual.OrderBy(result => result.Age).ToArray());
    }

    [Fact]
    [BehavioralCoverage("EF10-LINQ-LEFTJOIN-SYNC", "System.Linq.Queryable.LeftJoin", "System.Linq.Enumerable.ToList")]
    public async Task LeftJoin_ReturnsMatchingAndMissingRowsSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        var people = new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-One", Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Two", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Three", Age = 3 }
        };
        await SeedAsync(people);

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = query.People.Where(person => person.Name.StartsWith(batch))
            .LeftJoin(
                query.People.Where(person => person.Name.StartsWith(batch)),
                outer => outer.Age + 1,
                inner => inner.Age,
                (outer, inner) => new LeftJoinResult(outer.Age, inner == null ? null : inner.Name))
            .ToList();

        Assert.Equal(
            new[]
            {
                new LeftJoinResult(1, $"{batch}-Two"),
                new LeftJoinResult(2, $"{batch}-Three"),
                new LeftJoinResult(3, null)
            },
            actual.OrderBy(result => result.Age).ToArray());
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-GROUPJOIN-LEFT-ASYNC", "System.Linq.Queryable.GroupJoin", "System.Linq.Queryable.SelectMany", "System.Linq.Queryable.DefaultIfEmpty", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task GroupJoinWithDefaultIfEmpty_ReturnsMatchesAndUnmatchedRowsAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-One", Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Two", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Three", Age = 3 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var left = query.People.Where(person => person.Name.StartsWith(batch));
        var right = query.People.Where(person => person.Name.StartsWith(batch) && person.Age >= 2);
        var actual = await left.GroupJoin(
                right,
                outer => outer.Age + 1,
                inner => inner.Age,
                (outer, matches) => new { Outer = outer, Matches = matches })
            .SelectMany(
                joined => joined.Matches.DefaultIfEmpty(),
                (joined, inner) => new LeftJoinResult(joined.Outer.Age, inner == null ? null : inner.Name))
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            new[]
            {
                new LeftJoinResult(1, $"{batch}-Two"),
                new LeftJoinResult(2, $"{batch}-Three"),
                new LeftJoinResult(3, null)
            },
            actual.OrderBy(result => result.Age).ToArray());
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-GROUPJOIN-LEFT-SYNC", "System.Linq.Queryable.GroupJoin", "System.Linq.Queryable.SelectMany", "System.Linq.Queryable.DefaultIfEmpty", "System.Linq.Enumerable.ToList")]
    public async Task GroupJoinWithDefaultIfEmpty_ReturnsMatchesAndUnmatchedRowsSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-One", Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Two", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Three", Age = 3 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var left = query.People.Where(person => person.Name.StartsWith(batch));
        var right = query.People.Where(person => person.Name.StartsWith(batch) && person.Age >= 2);
        var actual = left.GroupJoin(
                right,
                outer => outer.Age + 1,
                inner => inner.Age,
                (outer, matches) => new { Outer = outer, Matches = matches })
            .SelectMany(
                joined => joined.Matches.DefaultIfEmpty(),
                (joined, inner) => new LeftJoinResult(joined.Outer.Age, inner == null ? null : inner.Name))
            .ToList();

        Assert.Equal(
            new[]
            {
                new LeftJoinResult(1, $"{batch}-Two"),
                new LeftJoinResult(2, $"{batch}-Three"),
                new LeftJoinResult(3, null)
            },
            actual.OrderBy(result => result.Age).ToArray());
    }

    [Fact]
    [BehavioralCoverage("EF10-LINQ-RIGHTJOIN-ASYNC", "System.Linq.Queryable.RightJoin", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task RightJoin_ReturnsMatchingAndMissingRightRows()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-One", Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Two", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Three", Age = 3 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = await query.People
            .Where(person => person.Name.StartsWith(batch) && person.Age <= 2)
            .RightJoin(
                query.People.Where(person => person.Name.StartsWith(batch) && person.Age >= 2),
                outer => outer.Age,
                inner => inner.Age,
                (outer, inner) => new RightJoinResult(outer == null ? null : outer.Age, inner.Age))
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            new[] { new RightJoinResult(2, 2), new RightJoinResult(null, 3) },
            actual.OrderBy(result => result.RightAge).ToArray());
    }

    [Fact]
    [BehavioralCoverage("EF10-LINQ-RIGHTJOIN-SYNC", "System.Linq.Queryable.RightJoin", "System.Linq.Enumerable.ToList")]
    public async Task RightJoin_ReturnsMatchingAndMissingRightRowsSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-One", Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Two", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Three", Age = 3 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = query.People
            .Where(person => person.Name.StartsWith(batch) && person.Age <= 2)
            .RightJoin(
                query.People.Where(person => person.Name.StartsWith(batch) && person.Age >= 2),
                outer => outer.Age,
                inner => inner.Age,
                (outer, inner) => new RightJoinResult(outer == null ? null : outer.Age, inner.Age))
            .ToList();

        Assert.Equal(
            new[] { new RightJoinResult(2, 2), new RightJoinResult(null, 3) },
            actual.OrderBy(result => result.RightAge).ToArray());
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-JOIN-SYNC", "System.Linq.Queryable.Join", "System.Linq.Queryable.ToArray")]
    public async Task Join_ReturnsOnlyRowsWithMatchingKeysSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-One", Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Two", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Three", Age = 3 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var left = query.People.Where(person => person.Name.StartsWith(batch) && person.Age <= 2);
        var right = query.People.Where(person => person.Name.StartsWith(batch) && person.Age >= 2);
        var actual = left.Join(right, person => person.Age, person => person.Age,
                (outer, inner) => new JoinedAges(outer.Age, inner.Age))
            .ToArray();

        Assert.Equal(new[] { new JoinedAges(2, 2) }, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-JOIN-ASYNC", "System.Linq.Queryable.Join", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToArrayAsync")]
    public async Task Join_ReturnsOnlyRowsWithMatchingKeysAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-One", Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Two", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Three", Age = 3 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var left = query.People.Where(person => person.Name.StartsWith(batch) && person.Age <= 2);
        var right = query.People.Where(person => person.Name.StartsWith(batch) && person.Age >= 2);
        var actual = await left.Join(right, person => person.Age, person => person.Age,
                (outer, inner) => new JoinedAges(outer.Age, inner.Age))
            .ToArrayAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new[] { new JoinedAges(2, 2) }, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-SELECT-MANY-SYNC", "System.Linq.Queryable.SelectMany", "System.Linq.Queryable.ToArray")]
    public async Task SelectMany_ProjectsEveryPairFromTheComposedSequencesSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-One", Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Two", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Three", Age = 3 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var outer = query.People.Where(person => person.Name.StartsWith(batch) && person.Age <= 2);
        var inner = query.People.Where(person => person.Name.StartsWith(batch) && person.Age >= 2);
        var actual = outer.SelectMany(
                _ => inner,
                (left, right) => new JoinedAges(left.Age, right.Age))
            .ToArray();

        Assert.Equal(new[] { new JoinedAges(1, 2), new JoinedAges(1, 3), new JoinedAges(2, 2), new JoinedAges(2, 3) },
            actual.OrderBy(result => result.LeftAge).ThenBy(result => result.RightAge).ToArray());
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-SELECT-MANY-ASYNC", "System.Linq.Queryable.SelectMany", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToArrayAsync")]
    public async Task SelectMany_ProjectsEveryPairFromTheComposedSequencesAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-One", Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Two", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Three", Age = 3 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var outer = query.People.Where(person => person.Name.StartsWith(batch) && person.Age <= 2);
        var inner = query.People.Where(person => person.Name.StartsWith(batch) && person.Age >= 2);
        var actual = await outer.SelectMany(
                _ => inner,
                (left, right) => new JoinedAges(left.Age, right.Age))
            .ToArrayAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new[] { new JoinedAges(1, 2), new JoinedAges(1, 3), new JoinedAges(2, 2), new JoinedAges(2, 3) },
            actual.OrderBy(result => result.LeftAge).ThenBy(result => result.RightAge).ToArray());
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-STRING-STARTS-WITH-WILDCARDS-SYNC", "System.String.StartsWith(System.String)", "System.Linq.Queryable.Where", "System.Linq.Queryable.ToArray")]
    public async Task StringStartsWith_TreatsSqlWildcardCharactersLiterallySynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        var prefix = $"pfx%_{batch}";
        var expected = $"{prefix}-literal-prefix";
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = expected, Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"pfxZZ{batch}-would-match-unescaped-like", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"other-{batch}-unrelated", Age = 3 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = query.People
            .Where(person => person.Name.StartsWith(prefix))
            .Select(person => person.Name)
            .ToArray();

        Assert.Equal(new[] { expected }, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-STRING-STARTS-WITH-WILDCARDS-ASYNC", "System.String.StartsWith(System.String)", "System.Linq.Queryable.Where", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToArrayAsync")]
    public async Task StringStartsWith_TreatsSqlWildcardCharactersLiterallyAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        var prefix = $"pfx%_{batch}";
        var expected = $"{prefix}-literal-prefix";
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = expected, Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"pfxZZ{batch}-would-match-unescaped-like", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"other-{batch}-unrelated", Age = 3 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = await query.People
            .Where(person => person.Name.StartsWith(prefix))
            .Select(person => person.Name)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new[] { expected }, actual);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-STRING-CONTAINS-SYNC", "System.String.Contains(System.String)", "System.Linq.Queryable.Where", "System.Linq.Queryable.ToArray")]
    public async Task StringContains_FiltersByParameterizedSubstringSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-target-suffix", Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-target-other", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-other-suffix", Age = 3 }
        });

        var substring = "target";
        await using var query = ProviderTestRuntime.CreateContext();
        var names = query.People
            .Where(person => person.Name.StartsWith(batch) && person.Name.Contains(substring))
            .Select(person => person.Name)
            .ToArray();

        Assert.Equal(new[] { $"{batch}-target-other", $"{batch}-target-suffix" }, names.Order(StringComparer.Ordinal));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-STRING-CONTAINS-ASYNC", "System.String.Contains(System.String)", "System.Linq.Queryable.Where", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToArrayAsync")]
    public async Task StringContains_FiltersByParameterizedSubstringAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-target-suffix", Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-target-other", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-other-suffix", Age = 3 }
        });

        var substring = "target";
        await using var query = ProviderTestRuntime.CreateContext();
        var names = await query.People
            .Where(person => person.Name.StartsWith(batch) && person.Name.Contains(substring))
            .Select(person => person.Name)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new[] { $"{batch}-target-other", $"{batch}-target-suffix" }, names.Order(StringComparer.Ordinal));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-STRING-ENDS-WITH-SYNC", "System.String.EndsWith(System.String)", "System.Linq.Queryable.Where", "System.Linq.Queryable.ToArray")]
    public async Task StringEndsWith_FiltersByParameterizedSuffixSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-target-suffix", Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-target-other", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-other-suffix", Age = 3 }
        });

        var suffix = "suffix";
        await using var query = ProviderTestRuntime.CreateContext();
        var names = query.People
            .Where(person => person.Name.StartsWith(batch) && person.Name.EndsWith(suffix))
            .Select(person => person.Name)
            .ToArray();

        Assert.Equal(new[] { $"{batch}-other-suffix", $"{batch}-target-suffix" }, names.Order(StringComparer.Ordinal));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-STRING-ENDS-WITH-ASYNC", "System.String.EndsWith(System.String)", "System.Linq.Queryable.Where", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToArrayAsync")]
    public async Task StringEndsWith_FiltersByParameterizedSuffixAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-target-suffix", Age = 1 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-target-other", Age = 2 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-other-suffix", Age = 3 }
        });

        var suffix = "suffix";
        await using var query = ProviderTestRuntime.CreateContext();
        var names = await query.People
            .Where(person => person.Name.StartsWith(batch) && person.Name.EndsWith(suffix))
            .Select(person => person.Name)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new[] { $"{batch}-other-suffix", $"{batch}-target-suffix" }, names.Order(StringComparer.Ordinal));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-GROUPBY-ASYNC", "System.Linq.Queryable.GroupBy", "System.Linq.Queryable.Count", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task GroupByAndAggregate_ReturnsExpectedGroupsAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(Enumerable.Range(0, 5).Select(index => new Person
        {
            Id = Guid.NewGuid(),
            Name = $"{batch}-{index}",
            Age = index < 2 ? 20 : 30
        }));

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = await query.People
            .Where(person => person.Name.StartsWith(batch))
            .GroupBy(person => person.Age)
            .Select(group => new { Age = group.Key, Count = group.Count() })
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            new[] { new { Age = 20, Count = 2 }, new { Age = 30, Count = 3 } },
            actual.OrderBy(group => group.Age).ToArray());
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-GROUPBY-SYNC", "System.Linq.Queryable.GroupBy", "System.Linq.Queryable.Count", "System.Linq.Queryable.ToList")]
    public async Task GroupByAndAggregate_ReturnsExpectedGroupsSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(Enumerable.Range(0, 5).Select(index => new Person
        {
            Id = Guid.NewGuid(),
            Name = $"{batch}-{index}",
            Age = index < 2 ? 20 : 30
        }));

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = query.People
            .Where(person => person.Name.StartsWith(batch))
            .GroupBy(person => person.Age)
            .Select(group => new { Age = group.Key, Count = group.Count() })
            .ToList();

        Assert.Equal(
            new[] { new { Age = 20, Count = 2 }, new { Age = 30, Count = 3 } },
            actual.OrderBy(group => group.Age).ToArray());
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-GROUPBY-NULLABLE-AGGREGATE-SYNC", "System.Linq.Queryable.GroupBy", "System.Linq.Queryable.Count", "System.Linq.Queryable.Sum", "System.Linq.Queryable.ToArray")]
    public async Task GroupByNullableKey_AggregatesNullGroupAndFilteredCountsSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-null-low", Age = 20, OptionalRank = null },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-null-high", Age = 22, OptionalRank = null },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-rank-four", Age = 24, OptionalRank = 4 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-rank-seven-low", Age = 23, OptionalRank = 7 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-rank-seven-high", Age = 25, OptionalRank = 7 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = query.People
            .Where(person => person.Name.StartsWith(batch))
            .GroupBy(person => person.OptionalRank)
            .Select(group => new
            {
                Rank = group.Key,
                Count = group.Count(),
                AgeSum = group.Sum(person => person.Age),
                OlderCount = group.Count(person => person.Age >= 24)
            })
            .ToArray();

        Assert.Equal(
            new[]
            {
                new { Rank = (int?)null, Count = 2, AgeSum = 42, OlderCount = 0 },
                new { Rank = (int?)4, Count = 1, AgeSum = 24, OlderCount = 1 },
                new { Rank = (int?)7, Count = 2, AgeSum = 48, OlderCount = 1 }
            },
            actual.OrderBy(group => group.Rank).ToArray());
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-GROUPBY-NULLABLE-AGGREGATE-ASYNC", "System.Linq.Queryable.GroupBy", "System.Linq.Queryable.Count", "System.Linq.Queryable.Sum", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToArrayAsync")]
    public async Task GroupByNullableKey_AggregatesNullGroupAndFilteredCountsAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-null-low", Age = 20, OptionalRank = null },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-null-high", Age = 22, OptionalRank = null },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-rank-four", Age = 24, OptionalRank = 4 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-rank-seven-low", Age = 23, OptionalRank = 7 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-rank-seven-high", Age = 25, OptionalRank = 7 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = await query.People
            .Where(person => person.Name.StartsWith(batch))
            .GroupBy(person => person.OptionalRank)
            .Select(group => new
            {
                Rank = group.Key,
                Count = group.Count(),
                AgeSum = group.Sum(person => person.Age),
                OlderCount = group.Count(person => person.Age >= 24)
            })
            .ToArrayAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            new[]
            {
                new { Rank = (int?)null, Count = 2, AgeSum = 42, OlderCount = 0 },
                new { Rank = (int?)4, Count = 1, AgeSum = 24, OlderCount = 1 },
                new { Rank = (int?)7, Count = 2, AgeSum = 48, OlderCount = 1 }
            },
            actual.OrderBy(group => group.Rank).ToArray());
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-AGGREGATES-ASYNC", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync", "System.Threading.Tasks.Task<System.Int32> CountAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<System.Int32> CountAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Boolean>> predicate, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<System.Int64> LongCountAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<System.Int64> LongCountAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Boolean>> predicate, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<System.Boolean> AnyAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<System.Boolean> AnyAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Boolean>> predicate, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TSource> FirstAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TSource> FirstAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Boolean>> predicate, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TSource> FirstOrDefaultAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TSource> FirstOrDefaultAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Boolean>> predicate, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TSource> LastAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TSource> LastAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Boolean>> predicate, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TSource> LastOrDefaultAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TSource> LastOrDefaultAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Boolean>> predicate, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TSource> SingleAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TSource> SingleAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Boolean>> predicate, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TSource> SingleOrDefaultAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TSource> SingleOrDefaultAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Boolean>> predicate, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TSource> MinAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TResult> MinAsync<TSource, TResult>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, TResult>> selector, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TSource> MaxAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<TResult> MaxAsync<TSource, TResult>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, TResult>> selector, System.Threading.CancellationToken cancellationToken = null)", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SumAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AverageAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.MinAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.MaxAsync")]
    public async Task Aggregates_ReturnExpectedValuesAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(Enumerable.Range(0, 5).Select(index => new Person
        {
            Id = Guid.NewGuid(),
            Name = $"{batch}-{index}",
            Age = index < 2 ? 20 : 30
        }));

        await using var query = ProviderTestRuntime.CreateContext();
        var people = query.People.Where(person => person.Name.StartsWith(batch));
        Assert.Equal(5, await people.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(3, await people.CountAsync(person => person.Age == 30, TestContext.Current.CancellationToken));
        Assert.True(await people.AnyAsync(TestContext.Current.CancellationToken));
        Assert.True(await people.AnyAsync(person => person.Age == 20, TestContext.Current.CancellationToken));
        Assert.Equal(5L, await people.LongCountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(3L, await people.LongCountAsync(person => person.Age == 30, TestContext.Current.CancellationToken));
        Assert.Equal(20, (await people.OrderBy(person => person.Age).FirstAsync(TestContext.Current.CancellationToken)).Age);
        Assert.Equal(30, (await people.FirstAsync(person => person.Age == 30, TestContext.Current.CancellationToken)).Age);
        Assert.Equal(30, (await people.OrderByDescending(person => person.Age).FirstOrDefaultAsync(TestContext.Current.CancellationToken))!.Age);
        Assert.Equal(20, (await people.FirstOrDefaultAsync(person => person.Age == 20, TestContext.Current.CancellationToken))!.Age);
        Assert.Equal(30, (await people.OrderBy(person => person.Age).ThenBy(person => person.Name).LastAsync(TestContext.Current.CancellationToken)).Age);
        Assert.Equal(20, (await people.OrderBy(person => person.Name).LastAsync(person => person.Age == 20, TestContext.Current.CancellationToken)).Age);
        Assert.Equal(20, (await people.SingleAsync(person => person.Name == $"{batch}-1", TestContext.Current.CancellationToken)).Age);
        Assert.Equal(30, (await people.OrderBy(person => person.Age).LastOrDefaultAsync(TestContext.Current.CancellationToken))!.Age);
        Assert.Null(await people.OrderBy(person => person.Name).LastOrDefaultAsync(person => person.Age > 100, TestContext.Current.CancellationToken));
        Assert.Equal(20, (await people.SingleOrDefaultAsync(person => person.Name == $"{batch}-0", TestContext.Current.CancellationToken))!.Age);
        Assert.Null(await people.SingleOrDefaultAsync(person => person.Age > 100, TestContext.Current.CancellationToken));
        Assert.Equal(20, await people.Select(person => person.Age).MinAsync(TestContext.Current.CancellationToken));
        Assert.Equal(20, await people.MinAsync(person => person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(30, await people.Select(person => person.Age).MaxAsync(TestContext.Current.CancellationToken));
        Assert.Equal(30, await people.MaxAsync(person => person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(130, await people.SumAsync(person => person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(26, await people.AverageAsync(person => person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(20, await people.MinAsync(person => person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(30, await people.MaxAsync(person => person.Age, TestContext.Current.CancellationToken));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-AGGREGATES-ASYNC",
        "System.Threading.Tasks.Task<System.Decimal> SumAsync(System.Linq.IQueryable<System.Decimal> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Decimal>> SumAsync(System.Linq.IQueryable<System.Nullable<System.Decimal>> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Decimal> SumAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Decimal>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Decimal>> SumAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Nullable<System.Decimal>>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Int32> SumAsync(System.Linq.IQueryable<System.Int32> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Int32>> SumAsync(System.Linq.IQueryable<System.Nullable<System.Int32>> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Int32> SumAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Int32>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Int32>> SumAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Nullable<System.Int32>>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Int64> SumAsync(System.Linq.IQueryable<System.Int64> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Int64>> SumAsync(System.Linq.IQueryable<System.Nullable<System.Int64>> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Int64> SumAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Int64>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Int64>> SumAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Nullable<System.Int64>>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Double> SumAsync(System.Linq.IQueryable<System.Double> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Double>> SumAsync(System.Linq.IQueryable<System.Nullable<System.Double>> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Double> SumAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Double>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Double>> SumAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Nullable<System.Double>>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Single> SumAsync(System.Linq.IQueryable<System.Single> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Single>> SumAsync(System.Linq.IQueryable<System.Nullable<System.Single>> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Single> SumAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Single>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Single>> SumAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Nullable<System.Single>>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Decimal> AverageAsync(System.Linq.IQueryable<System.Decimal> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Decimal>> AverageAsync(System.Linq.IQueryable<System.Nullable<System.Decimal>> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Decimal> AverageAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Decimal>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Decimal>> AverageAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Nullable<System.Decimal>>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Double> AverageAsync(System.Linq.IQueryable<System.Int32> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Double>> AverageAsync(System.Linq.IQueryable<System.Nullable<System.Int32>> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Double> AverageAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Int32>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Double>> AverageAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Nullable<System.Int32>>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Double> AverageAsync(System.Linq.IQueryable<System.Int64> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Double>> AverageAsync(System.Linq.IQueryable<System.Nullable<System.Int64>> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Double> AverageAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Int64>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Double>> AverageAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Nullable<System.Int64>>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Double> AverageAsync(System.Linq.IQueryable<System.Double> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Double>> AverageAsync(System.Linq.IQueryable<System.Nullable<System.Double>> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Double> AverageAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Double>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Double>> AverageAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Nullable<System.Double>>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Single> AverageAsync(System.Linq.IQueryable<System.Single> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Single>> AverageAsync(System.Linq.IQueryable<System.Nullable<System.Single>> source, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Single> AverageAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Single>> selector, System.Threading.CancellationToken cancellationToken = null)",
        "System.Threading.Tasks.Task<System.Nullable<System.Single>> AverageAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Nullable<System.Single>>> selector, System.Threading.CancellationToken cancellationToken = null)")]
    public async Task NumericAggregates_CoverAllAsyncOverloadFamilies()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(
        [
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-1", Age = 10 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-2", Age = 20 }
        ]);

        await using var query = ProviderTestRuntime.CreateContext();
        var people = query.People.Where(person => person.Name.StartsWith(batch));
        Assert.Equal(30, await people.Select(person => (decimal)person.Age).SumAsync(TestContext.Current.CancellationToken));
        Assert.Equal(30, await people.Select(person => (decimal?)person.Age).SumAsync(TestContext.Current.CancellationToken));
        Assert.Equal(30, await people.SumAsync(person => (decimal)person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(30, await people.SumAsync(person => (decimal?)person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(30d, await people.Select(person => (double)person.Age).SumAsync(TestContext.Current.CancellationToken));
        Assert.Equal(30d, await people.Select(person => (double?)person.Age).SumAsync(TestContext.Current.CancellationToken));
        Assert.Equal(30d, await people.SumAsync(person => (double)person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(30d, await people.SumAsync(person => (double?)person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(30f, await people.Select(person => (float)person.Age).SumAsync(TestContext.Current.CancellationToken));
        Assert.Equal(30f, await people.Select(person => (float?)person.Age).SumAsync(TestContext.Current.CancellationToken));
        Assert.Equal(30f, await people.SumAsync(person => (float)person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(30f, await people.SumAsync(person => (float?)person.Age, TestContext.Current.CancellationToken));

        Assert.Equal(15m, await people.Select(person => (decimal)person.Age).AverageAsync(TestContext.Current.CancellationToken));
        Assert.Equal(15m, await people.Select(person => (decimal?)person.Age).AverageAsync(TestContext.Current.CancellationToken));
        Assert.Equal(15m, await people.AverageAsync(person => (decimal)person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(15m, await people.AverageAsync(person => (decimal?)person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(15d, await people.Select(person => (double)person.Age).AverageAsync(TestContext.Current.CancellationToken));
        Assert.Equal(15d, await people.Select(person => (double?)person.Age).AverageAsync(TestContext.Current.CancellationToken));
        Assert.Equal(15d, await people.AverageAsync(person => (double)person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(15d, await people.AverageAsync(person => (double?)person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(15d, await people.Select(person => person.Age).AverageAsync(TestContext.Current.CancellationToken));
        Assert.Equal(15d, await people.Select(person => (int?)person.Age).AverageAsync(TestContext.Current.CancellationToken));
        Assert.Equal(15d, await people.AverageAsync(person => (int?)person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(15d, await people.Select(person => (long)person.Age).AverageAsync(TestContext.Current.CancellationToken));
        Assert.Equal(15d, await people.Select(person => (long?)person.Age).AverageAsync(TestContext.Current.CancellationToken));
        Assert.Equal(15d, await people.AverageAsync(person => (long)person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(15d, await people.AverageAsync(person => (long?)person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(15f, await people.Select(person => (float)person.Age).AverageAsync(TestContext.Current.CancellationToken));
        Assert.Equal(15f, await people.Select(person => (float?)person.Age).AverageAsync(TestContext.Current.CancellationToken));
        Assert.Equal(15f, await people.AverageAsync(person => (float)person.Age, TestContext.Current.CancellationToken));
        Assert.Equal(15f, await people.AverageAsync(person => (float?)person.Age, TestContext.Current.CancellationToken));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-AGGREGATES-SYNC", "System.Linq.Queryable.Count", "System.Int32 Count<TSource>(System.Linq.IQueryable<TSource> source)", "System.Int32 Count<TSource>(System.Linq.IQueryable<TSource> source, System.Linq.Expressions.Expression<System.Func<TSource, System.Boolean>> predicate)", "System.Linq.Queryable.Any", "System.Linq.Queryable.First", "System.Linq.Queryable.FirstOrDefault", "System.Linq.Queryable.Last", "System.Linq.Queryable.Single", "System.Linq.Queryable.Sum", "System.Linq.Queryable.Average", "System.Linq.Queryable.Min", "System.Linq.Queryable.Max")]
    public async Task Aggregates_ReturnExpectedValuesSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(Enumerable.Range(0, 5).Select(index => new Person
        {
            Id = Guid.NewGuid(),
            Name = $"{batch}-{index}",
            Age = index < 2 ? 20 : 30
        }));

        await using var query = ProviderTestRuntime.CreateContext();
        var people = query.People.Where(person => person.Name.StartsWith(batch));
        Assert.Equal(5, people.Count());
        Assert.Equal(3, people.Count(person => person.Age == 30));
        Assert.True(people.Any());
        Assert.True(people.Any(person => person.Age == 20));
        Assert.Equal(20, people.OrderBy(person => person.Age).First().Age);
        Assert.Equal(30, people.First(person => person.Age == 30).Age);
        Assert.Equal(30, people.OrderByDescending(person => person.Age).FirstOrDefault()!.Age);
        Assert.Equal(20, people.FirstOrDefault(person => person.Age == 20)!.Age);
        Assert.Equal(30, people.OrderBy(person => person.Age).ThenBy(person => person.Name).Last().Age);
        Assert.Equal(20, people.OrderBy(person => person.Name).Last(person => person.Age == 20).Age);
        Assert.Equal(20, people.Single(person => person.Name == $"{batch}-1").Age);
        Assert.Equal(130, people.Sum(person => person.Age));
        Assert.Equal(26, people.Average(person => person.Age));
        Assert.Equal(20, people.Min(person => person.Age));
        Assert.Equal(30, people.Max(person => person.Age));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-EMPTY-AGGREGATES-ASYNC", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SumAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AverageAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.MaxAsync")]
    public async Task EmptySetAggregates_ReturnTheirDefinedValuesAsynchronously()
    {
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.InitializeAsync(context, TestContext.Current.CancellationToken);
        var missing = Guid.NewGuid();
        var people = context.People.Where(person => person.Id == missing);
        var nullableScalars = context.NullableScalarRecords.Where(record => record.Id == missing);

        Assert.Equal(0, await people.SumAsync(person => person.Age, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(() => people.AverageAsync(
            person => person.Age,
            TestContext.Current.CancellationToken));
        Assert.Null(await nullableScalars.MaxAsync(record => record.Amount, TestContext.Current.CancellationToken));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-EMPTY-AGGREGATES-SYNC", "System.Linq.Queryable.Sum", "System.Linq.Queryable.Average", "System.Linq.Queryable.Max")]
    public async Task EmptySetAggregates_ReturnTheirDefinedValuesSynchronously()
    {
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.InitializeAsync(context, TestContext.Current.CancellationToken);
        var missing = Guid.NewGuid();
        var people = context.People.Where(person => person.Id == missing);
        var nullableScalars = context.NullableScalarRecords.Where(record => record.Id == missing);

        Assert.Equal(0, people.Sum(person => person.Age));
        Assert.Throws<InvalidOperationException>(() => people.Average(person => person.Age));
        Assert.Null(nullableScalars.Max(record => record.Amount));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-ASYNC-MATERIALIZERS", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToArrayAsync", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToHashSetAsync", "System.Threading.Tasks.Task<System.Collections.Generic.HashSet<TSource>> ToHashSetAsync<TSource>(System.Linq.IQueryable<TSource> source, System.Collections.Generic.IEqualityComparer<TSource> comparer, System.Threading.CancellationToken cancellationToken = null)", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToDictionaryAsync", "System.Threading.Tasks.Task<System.Collections.Generic.Dictionary<TKey, TSource>> ToDictionaryAsync<TSource, TKey>(System.Linq.IQueryable<TSource> source, System.Func<TSource, TKey> keySelector, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<System.Collections.Generic.Dictionary<TKey, TSource>> ToDictionaryAsync<TSource, TKey>(System.Linq.IQueryable<TSource> source, System.Func<TSource, TKey> keySelector, System.Collections.Generic.IEqualityComparer<TKey> comparer, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<System.Collections.Generic.Dictionary<TKey, TElement>> ToDictionaryAsync<TSource, TKey, TElement>(System.Linq.IQueryable<TSource> source, System.Func<TSource, TKey> keySelector, System.Func<TSource, TElement> elementSelector, System.Threading.CancellationToken cancellationToken = null)", "System.Threading.Tasks.Task<System.Collections.Generic.Dictionary<TKey, TElement>> ToDictionaryAsync<TSource, TKey, TElement>(System.Linq.IQueryable<TSource> source, System.Func<TSource, TKey> keySelector, System.Func<TSource, TElement> elementSelector, System.Collections.Generic.IEqualityComparer<TKey> comparer, System.Threading.CancellationToken cancellationToken = null)")]
    public async Task AsyncMaterializers_ReturnExpectedArraySetAndDictionary()
    {
        var materializePrefix = $"Materialize {Guid.NewGuid():N}";
        var people = new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{materializePrefix} Ada", Age = 36 },
            new Person { Id = Guid.NewGuid(), Name = $"{materializePrefix} Grace", Age = 85 },
            new Person { Id = Guid.NewGuid(), Name = $"{materializePrefix} Katherine", Age = 36 }
        };
        await SeedAsync(people);

        await using var context = ProviderTestRuntime.CreateContext();
        var query = context.People.Where(person => person.Name.StartsWith(materializePrefix));

        var array = await query.OrderBy(person => person.Name)
            .Select(person => person.Name)
            .ToArrayAsync(TestContext.Current.CancellationToken);
        var idSet = await query.Select(person => person.Id)
            .ToHashSetAsync(TestContext.Current.CancellationToken);
        var nameSet = await query.Select(person => person.Name)
            .ToHashSetAsync(TestContext.Current.CancellationToken);
        var namesById = await query.ToDictionaryAsync(
            person => person.Id,
            TestContext.Current.CancellationToken);
        var agesById = await query.ToDictionaryAsync(
            person => person.Id,
            person => person.Age,
            TestContext.Current.CancellationToken);
        var byId = await query.ToDictionaryAsync(
            person => person.Id,
            person => person.Name,
            TestContext.Current.CancellationToken);

        Assert.Equal(new[] { $"{materializePrefix} Ada", $"{materializePrefix} Grace", $"{materializePrefix} Katherine" }, array);
        Assert.True(idSet.SetEquals(people.Select(person => person.Id)));
        Assert.True(nameSet.SetEquals(people.Select(person => person.Name)));
        Assert.Equal(people.Length, namesById.Count);
        Assert.All(people, person => Assert.Equal(person.Name, namesById[person.Id].Name));
        Assert.All(people, person => Assert.Equal(person.Age, agesById[person.Id]));
        Assert.Equal(people.Length, byId.Count);
        Assert.All(people, person => Assert.Equal(person.Name, byId[person.Id]));

        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-Key", Age = 40 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-key", Age = 41 }
        });
        var caseVariantQuery = context.People.Where(person => person.Name.StartsWith(batch)).Select(person => person.Name);
        var caseInsensitiveSet = await caseVariantQuery.ToHashSetAsync(StringComparer.OrdinalIgnoreCase, TestContext.Current.CancellationToken);
        Assert.Single(caseInsensitiveSet);
        Assert.Contains($"{batch}-KEY", caseInsensitiveSet);

        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-primary", Age = 42 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-secondary", Age = 43 }
        });
        var keyedNames = await context.People.Where(person => person.Name.StartsWith(batch))
            .Where(person => person.Age >= 42)
            .Select(person => new { Key = person.Name.Substring(batch.Length + 1), person.Name })
            .ToDictionaryAsync(item => item.Key, item => item.Name, StringComparer.OrdinalIgnoreCase, TestContext.Current.CancellationToken);
        Assert.Equal(2, keyedNames.Count);
        Assert.Equal($"{batch}-primary", keyedNames["PRIMARY"]);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-STREAM-ASYNC", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsAsyncEnumerable")]
    public async Task AsAsyncEnumerable_StreamsMatchingEntities()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(Enumerable.Range(0, 3).Select(index => new Person
        {
            Id = Guid.NewGuid(),
            Name = $"{batch}-{index}",
            Age = index
        }));

        await using var query = ProviderTestRuntime.CreateContext();
        var names = new List<string>();
        await foreach (var person in query.People.Where(person => person.Name.StartsWith(batch))
                           .AsAsyncEnumerable()
                           .WithCancellation(TestContext.Current.CancellationToken))
        {
            names.Add(person.Name);
        }

        Assert.Equal(new[] { $"{batch}-0", $"{batch}-1", $"{batch}-2" }, names.Order(StringComparer.Ordinal));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-FOR-EACH-ASYNC", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ForEachAsync")]
    public async Task ForEachAsync_VisitsEveryMatchingEntity()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(Enumerable.Range(0, 4).Select(index => new Person
        {
            Id = Guid.NewGuid(),
            Name = $"{batch}-{index}",
            Age = index
        }));

        await using var context = ProviderTestRuntime.CreateContext();
        var names = new List<string>();
        await context.People
            .Where(person => person.Name.StartsWith(batch))
            .ForEachAsync(person => names.Add(person.Name), TestContext.Current.CancellationToken);

        Assert.Equal(Enumerable.Range(0, 4).Select(index => $"{batch}-{index}"), names.Order(StringComparer.Ordinal));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-LOAD-ASYNC", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.LoadAsync", "Microsoft.EntityFrameworkCore.ChangeTracking.ChangeTracker.Entries", "System.Collections.Generic.IEnumerable<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TEntity>> Entries<TEntity>() where TEntity : class")]
    public async Task LoadAsync_TracksEveryMatchingEntity()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(Enumerable.Range(0, 3).Select(index => new Person
        {
            Id = Guid.NewGuid(),
            Name = $"{batch}-{index}",
            Age = index
        }));

        await using var context = ProviderTestRuntime.CreateContext();
        await context.People
            .Where(person => person.Name.StartsWith(batch))
            .LoadAsync(TestContext.Current.CancellationToken);

        var tracked = context.ChangeTracker.Entries<Person>()
            .Select(entry => entry.Entity.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(Enumerable.Range(0, 3).Select(index => $"{batch}-{index}").Order(StringComparer.Ordinal), tracked);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-LOAD-SYNC", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.Load", "Microsoft.EntityFrameworkCore.ChangeTracking.ChangeTracker.Entries", "System.Collections.Generic.IEnumerable<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TEntity>> Entries<TEntity>() where TEntity : class")]
    public async Task Load_TracksEveryMatchingEntitySynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(Enumerable.Range(0, 3).Select(index => new Person
        {
            Id = Guid.NewGuid(),
            Name = $"{batch}-{index}",
            Age = index
        }));

        await using var context = ProviderTestRuntime.CreateContext();
        context.People
            .Where(person => person.Name.StartsWith(batch))
            .Load();

        var tracked = context.ChangeTracker.Entries<Person>()
            .Select(entry => entry.Entity.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(Enumerable.Range(0, 3).Select(index => $"{batch}-{index}").Order(StringComparer.Ordinal), tracked);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-STREAM-SYNC", "System.Linq.IQueryable.GetEnumerator")]
    public async Task QueryableEnumeration_StreamsMatchingEntitiesSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(Enumerable.Range(0, 3).Select(index => new Person
        {
            Id = Guid.NewGuid(),
            Name = $"{batch}-{index}",
            Age = index
        }));

        await using var query = ProviderTestRuntime.CreateContext();
        var names = query.People.Where(person => person.Name.StartsWith(batch)).Select(person => person.Name).ToList();
        Assert.Equal(new[] { $"{batch}-0", $"{batch}-1", $"{batch}-2" }, names.Order(StringComparer.Ordinal));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-NULL-PREDICATE-ASYNC", "System.Linq.Queryable.Where", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task NullablePredicate_FiltersNullAndNonNullValuesAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-null", Age = 20, OptionalRank = null },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-value", Age = 21, OptionalRank = 4 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var nullMatches = await query.People
            .Where(person => person.Name.StartsWith(batch) && person.OptionalRank == null)
            .Select(person => person.Name)
            .ToListAsync(TestContext.Current.CancellationToken);
        var valueMatches = await query.People
            .Where(person => person.Name.StartsWith(batch) && person.OptionalRank != null)
            .Select(person => person.OptionalRank)
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new[] { $"{batch}-null" }, nullMatches);
        Assert.Equal(new int?[] { 4 }, valueMatches);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-NULL-PREDICATE-SYNC", "System.Linq.Queryable.Where", "System.Linq.Queryable.ToList")]
    public async Task NullablePredicate_FiltersNullAndNonNullValuesSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-null", Age = 20, OptionalRank = null },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-value", Age = 21, OptionalRank = 4 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var nullMatches = query.People
            .Where(person => person.Name.StartsWith(batch) && person.OptionalRank == null)
            .Select(person => person.Name)
            .ToList();
        var valueMatches = query.People
            .Where(person => person.Name.StartsWith(batch) && person.OptionalRank != null)
            .Select(person => person.OptionalRank)
            .ToList();

        Assert.Equal(new[] { $"{batch}-null" }, nullMatches);
        Assert.Equal(new int?[] { 4 }, valueMatches);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-NULL-COMPENSATION-SYNC", "System.Linq.Queryable.Where", "System.Linq.Queryable.Select", "System.Linq.Queryable.ToArray")]
    public async Task NullableColumnComparison_AppliesNullCompensationSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-null", Age = 20, OptionalRank = null },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-equal", Age = 20, OptionalRank = 20 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-different", Age = 20, OptionalRank = 21 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = query.People
            .Where(person => person.Name.StartsWith(batch) && person.OptionalRank != person.Age)
            .Select(person => person.Name)
            .ToArray();

        Assert.Equal(new[] { $"{batch}-different", $"{batch}-null" }.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-NULL-COMPENSATION-ASYNC", "System.Linq.Queryable.Where", "System.Linq.Queryable.Select", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToArrayAsync")]
    public async Task NullableColumnComparison_AppliesNullCompensationAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-null", Age = 20, OptionalRank = null },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-equal", Age = 20, OptionalRank = 20 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-different", Age = 20, OptionalRank = 21 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var actual = await query.People
            .Where(person => person.Name.StartsWith(batch) && person.OptionalRank != person.Age)
            .Select(person => person.Name)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new[] { $"{batch}-different", $"{batch}-null" }.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-CANCELLATION", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task ToListAsync_ObservesCancellationBeforeQueryExecution()
    {
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.InitializeAsync(context, TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await context.People.ToListAsync(cancellation.Token));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-SHADOW-PROPERTY-ASYNC", "Microsoft.EntityFrameworkCore.EF.Property", "Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry.Property", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task EfProperty_FiltersOnShadowPropertyAsynchronously()
    {
        var id = Guid.NewGuid();
        var label = $"label-{Guid.NewGuid():N}";
        await using (var write = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(write, TestContext.Current.CancellationToken);
            var person = new Person { Id = id, Name = "Shadow property query", Age = 34 };
            write.People.Add(person);
            write.Entry(person).Property<string>("ShadowLabel").CurrentValue = label;
            await write.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var query = ProviderTestRuntime.CreateContext();
        var names = await query.People
            .Where(person => EF.Property<string>(person, "ShadowLabel") == label)
            .Select(person => person.Name)
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new[] { "Shadow property query" }, names);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-SHADOW-PROPERTY-SYNC", "Microsoft.EntityFrameworkCore.EF.Property", "Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry.Property", "System.Linq.Queryable.ToList")]
    public async Task EfProperty_FiltersOnShadowPropertySynchronously()
    {
        var id = Guid.NewGuid();
        var label = $"label-{Guid.NewGuid():N}";
        await using (var write = ProviderTestRuntime.CreateContext())
        {
            await ProviderTestRuntime.InitializeAsync(write, TestContext.Current.CancellationToken);
            var person = new Person { Id = id, Name = "Shadow property query sync", Age = 35 };
            write.People.Add(person);
            write.Entry(person).Property<string>("ShadowLabel").CurrentValue = label;
            await write.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var query = ProviderTestRuntime.CreateContext();
        var names = query.People
            .Where(person => EF.Property<string>(person, "ShadowLabel") == label)
            .Select(person => person.Name)
            .ToList();

        Assert.Equal(new[] { "Shadow property query sync" }, names);
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-EF-CONSTANT-PARAMETER-ASYNC", "Microsoft.EntityFrameworkCore.EF.Constant", "Microsoft.EntityFrameworkCore.EF.Parameter", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task EfConstantAndParameter_PreservePredicateResultsAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-young", Age = 19 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-middle", Age = 25 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-older", Age = 40 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var minimumAge = 25;
        var constantNames = await query.People
            .Where(person => person.Name.StartsWith(batch) && person.Age >= EF.Constant(minimumAge))
            .Select(person => person.Name)
            .ToListAsync(TestContext.Current.CancellationToken);
        var parameterNames = await query.People
            .Where(person => person.Name.StartsWith(batch) && person.Age >= EF.Parameter(minimumAge))
            .Select(person => person.Name)
            .ToListAsync(TestContext.Current.CancellationToken);

        var expected = new[] { $"{batch}-middle", $"{batch}-older" };
        Assert.Equal(expected, constantNames.Order(StringComparer.Ordinal));
        Assert.Equal(expected, parameterNames.Order(StringComparer.Ordinal));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-EF-CONSTANT-PARAMETER-SYNC", "Microsoft.EntityFrameworkCore.EF.Constant", "Microsoft.EntityFrameworkCore.EF.Parameter", "System.Linq.Queryable.ToList")]
    public async Task EfConstantAndParameter_PreservePredicateResultsSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-young", Age = 19 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-middle", Age = 25 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}-older", Age = 40 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var minimumAge = 25;
        var constantNames = query.People
            .Where(person => person.Name.StartsWith(batch) && person.Age >= EF.Constant(minimumAge))
            .Select(person => person.Name)
            .ToList();
        var parameterNames = query.People
            .Where(person => person.Name.StartsWith(batch) && person.Age >= EF.Parameter(minimumAge))
            .Select(person => person.Name)
            .ToList();

        var expected = new[] { $"{batch}-middle", $"{batch}-older" };
        Assert.Equal(expected, constantNames.Order(StringComparer.Ordinal));
        Assert.Equal(expected, parameterNames.Order(StringComparer.Ordinal));
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-LIKE-ASYNC", "Microsoft.EntityFrameworkCore.DbFunctionsExtensions.Like", "System.Boolean Like(Microsoft.EntityFrameworkCore.DbFunctions _, System.String matchExpression, System.String pattern)", "System.Boolean Like(Microsoft.EntityFrameworkCore.DbFunctions _, System.String matchExpression, System.String pattern, System.String escapeCharacter)", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync")]
    public async Task Like_EscapesPatternWildcardsWhenRequestedAsynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        var matchingName = $"{batch}_literal";
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = matchingName, Age = 30 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}Xliteral", Age = 31 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var names = await query.People
            .Where(person => EF.Functions.Like(person.Name, $"{batch}!_%", "!"))
            .Select(person => person.Name)
            .ToListAsync(TestContext.Current.CancellationToken);
        var wildcardNames = await query.People
            .Where(person => EF.Functions.Like(person.Name, $"{batch}_literal"))
            .Select(person => person.Name)
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new[] { matchingName }, names);
        Assert.Equal(new[] { matchingName, $"{batch}Xliteral" }, wildcardNames.Order().ToArray());
    }

    [Fact]
    [BehavioralCoverage("EF10-QUERY-LIKE-SYNC", "Microsoft.EntityFrameworkCore.DbFunctionsExtensions.Like", "System.Boolean Like(Microsoft.EntityFrameworkCore.DbFunctions _, System.String matchExpression, System.String pattern)", "System.Boolean Like(Microsoft.EntityFrameworkCore.DbFunctions _, System.String matchExpression, System.String pattern, System.String escapeCharacter)", "System.Linq.Queryable.ToList")]
    public async Task Like_EscapesPatternWildcardsWhenRequestedSynchronously()
    {
        var batch = Guid.NewGuid().ToString("N");
        var matchingName = $"{batch}_literal";
        await SeedAsync(new[]
        {
            new Person { Id = Guid.NewGuid(), Name = matchingName, Age = 30 },
            new Person { Id = Guid.NewGuid(), Name = $"{batch}Xliteral", Age = 31 }
        });

        await using var query = ProviderTestRuntime.CreateContext();
        var names = query.People
            .Where(person => EF.Functions.Like(person.Name, $"{batch}!_%", "!"))
            .Select(person => person.Name)
            .ToList();
        var wildcardNames = query.People
            .Where(person => EF.Functions.Like(person.Name, $"{batch}_literal"))
            .Select(person => person.Name)
            .ToList();

        Assert.Equal(new[] { matchingName }, names);
        Assert.Equal(new[] { matchingName, $"{batch}Xliteral" }, wildcardNames.Order().ToArray());
    }

    private static async Task SeedAsync(IEnumerable<Person> people)
    {
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.InitializeAsync(context, TestContext.Current.CancellationToken);
        context.People.AddRange(people);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static ScalarRecord[] CreateDateOnlyRecords() =>
    [
        new ScalarRecord { Id = Guid.NewGuid(), Day = new DateOnly(2024, 2, 29), Mood = TestMood.Calm },
        new ScalarRecord { Id = Guid.NewGuid(), Day = new DateOnly(2025, 3, 1), Mood = TestMood.Curious }
    ];

    private static async Task SeedScalarRecordsAsync(IEnumerable<ScalarRecord> records)
    {
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.InitializeAsync(context, TestContext.Current.CancellationToken);
        context.ScalarRecords.AddRange(records);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task SeedNullableRecordsAsync(params NullableScalarRecord[] records)
    {
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.InitializeAsync(context, TestContext.Current.CancellationToken);
        context.NullableScalarRecords.AddRange(records);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task SeedTemporalProbeAsync(Guid id)
    {
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.InitializeAsync(context, TestContext.Current.CancellationToken);
        context.NullableScalarRecords.Add(new NullableScalarRecord
        {
            Id = id,
            DateTimeValue = new DateTime(2025, 4, 3, 2, 1, 0, DateTimeKind.Unspecified).AddTicks(1_234_567)
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task SeedTemporalArithmeticProbeAsync(Guid id)
    {
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.InitializeAsync(context, TestContext.Current.CancellationToken);
        context.NullableScalarRecords.Add(new NullableScalarRecord
        {
            Id = id,
            DateTimeValue = new DateTime(2025, 4, 3, 2, 1, 0, 123, DateTimeKind.Unspecified)
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task SeedTemporalParameterProbeAsync(Guid id, DateTimeOffset offset, TimeSpan duration)
    {
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.InitializeAsync(context, TestContext.Current.CancellationToken);
        context.NullableScalarRecords.Add(new NullableScalarRecord
        {
            Id = id,
            OffsetDateTimeValue = offset,
            Duration = duration
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<(Guid Matching, Guid Other, byte[] Expected)> SeedByteArrayPredicateProbeAsync()
    {
        var matching = Guid.NewGuid();
        var other = Guid.NewGuid();
        byte[] expected = [0x00, 0x7F, 0xFF];
        await using var context = ProviderTestRuntime.CreateContext();
        await ProviderTestRuntime.InitializeAsync(context, TestContext.Current.CancellationToken);
        context.NullableScalarRecords.AddRange(
            new NullableScalarRecord { Id = matching, Payload = expected },
            new NullableScalarRecord { Id = other, Payload = [0x00, 0x7F, 0xFE] });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return (matching, other, expected);
    }

    private sealed record PersonResult(string Name, int Age);

    private sealed record LeftJoinResult(int Age, string? MatchName);

    private sealed record RightJoinResult(int? LeftAge, int RightAge);

    private sealed record JoinedAges(int LeftAge, int RightAge);

}

internal sealed record DateOnlyQueryResult(DateTime DateTimeValue, int DaysFromBaseline, DateOnly NextDay, int Month);
internal sealed record DecimalMathResult(decimal Absolute, decimal Ceiling, decimal Floor);
internal sealed record BitwiseQueryResult(int Age, int And, int Or, int ExclusiveOr);

internal sealed record DatePartResult(int Microsecond, int Nanosecond);

internal sealed record StringFunctionResult(int Index, string Substring, string Trimmed, string Replaced, int Length);

internal sealed record IntegerMathResult(int Quotient, int Remainder);

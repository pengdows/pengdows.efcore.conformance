using System.Linq.Expressions;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace pengdows.efcore.conformance.EF10.Relational;

public enum FunctionKind
{
    None,
    First,
    Second,
}

/// <summary>One row the scalar-function cases query. All DateTime values are UTC, so every provider's default mapping accepts them.</summary>
public sealed class FunctionProbe
{
    public Guid Id { get; set; }

    public Guid Batch { get; set; }

    public int Number { get; set; }

    /// <summary>No two values differ only by case, so the database's default collation cannot change a result.</summary>
    public string Text { get; set; } = "";

    /// <summary>Values that differ by case, for the StringComparison cases only.</summary>
    public string Word { get; set; } = "";

    public string Suffix { get; set; } = "";

    public string Digits { get; set; } = "";

    public string LongText { get; set; } = "";

    public double Real { get; set; }

    public double Unit { get; set; }

    public bool Flag { get; set; }

    public char Letter { get; set; }

    public int LetterCode { get; set; }

    public FunctionKind Kind { get; set; }

    public Guid Key { get; set; }

    public byte[] Bytes { get; set; } = [];

    public DateTime Moment { get; set; }

    public DateTime? MaybeMoment { get; set; }

    public DateTimeOffset Stamp { get; set; }

    public DateTimeOffset? MaybeStamp { get; set; }

    public DateOnly Day { get; set; }

    public TimeSpan Span { get; set; }
}

/// <summary>
/// One observable behavior: a query and its expected result. The same query over the seeded rows in memory gives the
/// expected result, unless the function only exists in SQL, in which case the case states the expected row numbers.
/// </summary>
internal sealed record ScalarFunctionCase(
    Func<IQueryable<FunctionProbe>, IQueryable<object>> Query,
    IReadOnlyList<object>? Expected,
    bool IsPredicate);

/// <summary>
/// Cases are keyed by upstream behavior name (area "query-functions"), with "/variant" where one behavior needs several.
/// Every function sits in a predicate or grouping key: EF evaluates a final projection in memory, which would hide a
/// function the database never computed.
/// </summary>
internal static class ScalarFunctionCases
{
    public static IReadOnlyDictionary<string, ScalarFunctionCase> All { get; } = Build();

    public static IReadOnlyList<FunctionProbe> CreateRows(Guid batch)
    {
        (string Text, string Word, string Suffix, string Digits, double Real, double Unit, char Letter, FunctionKind Kind, string Key, byte[] Bytes, DateTime Moment, TimeSpan Span)[] seeds =
        [
            ("Alpha one", "Alpha", "one", "1", 1.25, 0.5, 'a', FunctionKind.First, "a1b2c3d4-0000-4000-8000-00000000000a", [1, 2], Utc(2024, 2, 29, 13, 45, 30, 125), new TimeSpan(1, 30, 0)),
            ("50% off", "ALPHA", "%", "20", 2.6, -0.5, 'B', FunctionKind.Second, "a1b2c3d4-0000-4000-8000-00000000000b", [], Utc(2023, 12, 31, 23, 59, 59, 500), new TimeSpan(0, 0, 45)),
            (@"back\slash", "the Alphabet", @"\", "300", -1.75, 1, 'c', FunctionKind.None, "a1b2c3d4-0000-4000-8000-00000000000c", [3], Utc(2025, 1, 1), new TimeSpan(23, 59, 59)),
            ("under_score", "Beta", "a_b", "4000", 0.5, -1, 'D', FunctionKind.First, "a1b2c3d4-0000-4000-8000-00000000000d", [4], Utc(2000, 6, 15, 6, 7, 8), new TimeSpan(12, 0, 0)),
            ("  padded  ", "new Alpha", "two", "5", 10.4, 0, 'e', FunctionKind.None, "a1b2c3d4-0000-4000-8000-00000000000e", [5], Utc(1999, 11, 30, 18, 30), new TimeSpan(0, 15, 0)),
            ("first\nsecond", "Gamma", "three", "66", -3.2, 0.25, 'f', FunctionKind.Second, "a1b2c3d4-0000-4000-8000-00000000000f", [6], Utc(2100, 7, 4, 12), new TimeSpan(0, 2, 0, 0, 500)),
        ];

        return seeds.Select((seed, index) => new FunctionProbe
        {
            Id = Guid.NewGuid(),
            Batch = batch,
            Number = index + 1,
            Text = seed.Text,
            Word = seed.Word,
            Suffix = seed.Suffix,
            Digits = seed.Digits,
            // Longer than the 8000 bytes SQL Server keeps in a bounded string.
            LongText = index % 2 == 0 ? new string('x', 9000) + "needle" : new string('x', 9000),
            Real = seed.Real,
            Unit = seed.Unit,
            Flag = index % 2 == 0,
            Letter = seed.Letter,
            LetterCode = seed.Letter,
            Kind = seed.Kind,
            Key = Guid.Parse(seed.Key),
            Bytes = seed.Bytes,
            Moment = seed.Moment,
            MaybeMoment = index < 2 ? null : seed.Moment,
            Stamp = new DateTimeOffset(seed.Moment),
            MaybeStamp = index < 2 ? null : new DateTimeOffset(seed.Moment),
            Day = DateOnly.FromDateTime(seed.Moment),
            Span = seed.Span,
        }).ToArray();
    }

    private static DateTime Utc(int year, int month, int day, int hour = 0, int minute = 0, int second = 0, int millisecond = 0)
        => new(year, month, day, hour, minute, second, millisecond, DateTimeKind.Utc);

    private static Dictionary<string, ScalarFunctionCase> Build()
    {
        var cases = new Dictionary<string, ScalarFunctionCase>(StringComparer.Ordinal);
        AddStrings(cases);
        AddStringConcat(cases);
        AddStringComparison(cases);
        AddRegex(cases);
        AddNumbersAndConversions(cases);
        AddDateTime(cases);
        AddDateTimeOffset(cases);
        AddDateOnlyAndTimeSpan(cases);
        return cases;
    }

    private static void Where(Dictionary<string, ScalarFunctionCase> cases, string name, Expression<Func<FunctionProbe, bool>> predicate, params int[] expected)
        => cases.Add(name, new ScalarFunctionCase(
            rows => rows.Where(predicate).Select(row => (object)row.Number),
            expected.Length == 0 ? null : expected.Cast<object>().ToArray(),
            IsPredicate: true));

    private static void Query(Dictionary<string, ScalarFunctionCase> cases, string name, Func<IQueryable<FunctionProbe>, IQueryable<object>> query, bool isPredicate = false)
        => cases.Add(name, new ScalarFunctionCase(query, null, isPredicate));

    private static void AddStrings(Dictionary<string, ScalarFunctionCase> c)
    {
        var term = "Alpha";
        var special = @"%_\'"";--[]";
        var length = 5;
        var start = 6;
        var escaped = @"back\";
        string? none = null;

        Where(c, "string.contains_constant", r => r.Text.Contains("lpha"));
        Where(c, "string.contains_with_parameter", r => r.Text.Contains(term));
        Where(c, "string.contains_escapes_backslash", r => r.Text.Contains(@"\"));
        Where(c, "string.contains_escapes_wildcard", r => r.Text.Contains("%"));
        Where(c, "string.contains_special_characters_no_match", r => r.Text.Contains(special) || r.Number == 1);
        Where(c, "string.starts_with_constant", r => r.Text.StartsWith("Alpha"));
        Where(c, "string.starts_with_escapes_backslash", r => r.Suffix.StartsWith(@"\"));
        Where(c, "string.starts_with_escapes_wildcard", r => r.Suffix.StartsWith("%"));
        Where(c, "string.starts_with_parameter_containing_escape_char", r => r.Text.StartsWith(escaped));
        Where(c, "string.starts_with_null_and_constant", r => r.Text.StartsWith(none!) || r.Text.StartsWith("under"), 4);
        Where(c, "string.ends_with_constant", r => r.Text.EndsWith("one"));
        Where(c, "string.ends_with_escapes_backslash", r => r.Suffix.EndsWith(@"\"));
        Where(c, "string.ends_with_escapes_wildcard", r => r.Suffix.EndsWith("%"));
        Where(c, "string.ends_with_null_and_constant", r => r.Text.EndsWith(none!) || r.Text.EndsWith("score"), 4);
        Where(c, "string.equals_method", r => r.Text.Equals("Alpha one"));
        Where(c, "string.index_of_over_max_length_string", r => r.LongText.IndexOf("needle") == 9000);
        Where(c, "string.length", r => r.Text.Length == 7);
        Where(c, "string.pad_left_default_char", r => r.Suffix.PadLeft(5) == "  one");
        Where(c, "string.pad_left_with_char", r => r.Suffix.PadLeft(5, '*') == "**one");
        Where(c, "string.pad_left_length_parameter", r => r.Suffix.PadLeft(length) == "  one");
        Where(c, "string.pad_left_with_char_length_parameter", r => r.Suffix.PadLeft(length, '*') == "**one");
        // The bar keeps databases that ignore trailing spaces in comparisons from matching an unpadded value.
        Where(c, "string.pad_right_default_char", r => r.Suffix.PadRight(5) + "|" == "one  |");
        Where(c, "string.pad_right_with_char", r => r.Suffix.PadRight(5, '*') == "one**");
        Where(c, "string.pad_right_length_parameter", r => r.Suffix.PadRight(length) + "|" == "one  |");
        Where(c, "string.pad_right_with_char_length_parameter", r => r.Suffix.PadRight(length, '*') == "one**");
        Where(c, "string.remove_from_index", r => r.Text.Remove(5) == "Alpha");
        Where(c, "string.remove_with_count", r => r.Text.Remove(1, 4) == "A one");
        Where(c, "string.replace", r => r.Text.Replace("one", "1") == "Alpha 1");
        Where(c, "string.substring_start_and_length", r => r.Text.Substring(2, 3) == "pha");
        Where(c, "string.substring_start_and_length/column_length", r => r.Text.Substring(0, r.Number) == "A");
        Where(c, "string.substring_start_from_index_of", r => r.Text.Substring(r.Text.IndexOf("o") + 1) == "ne");
        Where(c, "string.substring_start_only_constant", r => r.Text.Substring(6) == "one");
        Where(c, "string.substring_start_only_parameter", r => r.Text.Substring(start) == "one");
        Where(c, "string.to_lower", r => r.Text.ToLower() == "alpha one");
        Where(c, "string.to_upper", r => r.Text.ToUpper() == "ALPHA ONE");
        Where(c, "like.prefix_pattern", r => EF.Functions.Like(r.Text, "Alpha%"), 1);
        Where(c, "like.pattern_with_backslash_empty_escape", r => EF.Functions.Like(r.Suffix, @"\"), 3);
        Where(c, "char.to_lower", r => char.ToLower(r.Letter) == 'b');
        Where(c, "char.to_upper", r => char.ToUpper(r.Letter) == 'A');
    }

    private static void AddStringConcat(Dictionary<string, ScalarFunctionCase> c)
    {
        object[] objects = ["Alpha", " ", "one"];
        object[] singleObject = ["Alpha one"];
        string[] strings = ["Alpha", " ", "one"];
        string[] singleString = ["Alpha one"];
        IEnumerable<int> numbers = [4, 0, 0, 0];
        IEnumerable<int> singleNumber = [20];
        IEnumerable<string> texts = new List<string> { "Alpha", " ", "one" };
        IEnumerable<string> singleText = new List<string> { "Alpha one" };
        object whole = "Alpha one";
        object prefix = "Alpha ";
        object head = "Alpha";
        object space = " ";
        object empty = "";
        var stringHead = "Alpha";
        var stringSpace = " ";

        Where(c, "string.concat_explicit_object_array", r => string.Concat(objects) == r.Text);
        Where(c, "string.concat_explicit_object_array_single", r => string.Concat(singleObject) == r.Text);
        Where(c, "string.concat_explicit_string_array", r => string.Concat(strings) == r.Text);
        Where(c, "string.concat_explicit_string_array_single", r => string.Concat(singleString) == r.Text);
        Where(c, "string.concat_generic_enumerable", r => string.Concat(numbers) == r.Digits);
        Where(c, "string.concat_generic_enumerable_single", r => string.Concat(singleNumber) == r.Digits);
        Where(c, "string.concat_string_enumerable", r => string.Concat(texts) == r.Text);
        Where(c, "string.concat_string_enumerable_single", r => string.Concat(singleText) == r.Text);
        Where(c, "string.concat_single_object", r => string.Concat(whole) == r.Text);
        Where(c, "string.concat_object_and_column", r => string.Concat(prefix, r.Suffix) == r.Text);
        Where(c, "string.concat_two_objects_and_column", r => string.Concat(head, space, r.Suffix) == r.Text);
        Where(c, "string.concat_object_array_with_column", r => string.Concat(new object[] { head, space, r.Suffix }) == r.Text);
        Where(c, "string.concat_params_object_array_with_column", r => string.Concat(new object[] { head, space, empty, empty, r.Suffix }) == r.Text);
        Where(c, "string.concat_string_array_with_column", r => string.Concat(new string[] { stringHead, stringSpace, r.Suffix }) == r.Text);
    }

    private static void AddStringComparison(Dictionary<string, ScalarFunctionCase> c)
    {
        (string Name, Expression<Func<FunctionProbe, StringComparison, bool>> Predicate)[] functions =
        [
            ("contains", (r, comparison) => r.Word.Contains("Alpha", comparison)),
            ("starts_with", (r, comparison) => r.Word.StartsWith("Alpha", comparison)),
            ("ends_with", (r, comparison) => r.Word.EndsWith("Alpha", comparison)),
            ("equals", (r, comparison) => r.Word.Equals("Alpha", comparison)),
            ("static_equals", (r, comparison) => string.Equals(r.Word, "Alpha", comparison)),
            ("index_of", (r, comparison) => r.Word.IndexOf("Alpha", comparison) == 0),
        ];
        (string Name, StringComparison Value)[] comparisons =
        [
            ("current_culture", StringComparison.CurrentCulture),
            ("current_culture_ignore_case", StringComparison.CurrentCultureIgnoreCase),
            ("invariant_culture", StringComparison.InvariantCulture),
            ("invariant_culture_ignore_case", StringComparison.InvariantCultureIgnoreCase),
            ("ordinal", StringComparison.Ordinal),
            ("ordinal_ignore_case", StringComparison.OrdinalIgnoreCase),
        ];

        foreach (var function in functions)
        {
            foreach (var comparison in comparisons)
            {
                Where(c, $"string_comparison.{function.Name}_{comparison.Name}", Bind(function.Predicate, Expression.Constant(comparison.Value)));
            }

            // A captured variable, which EF sends as a query parameter.
            var captured = StringComparison.OrdinalIgnoreCase;
            Expression<Func<StringComparison>> parameter = () => captured;
            Where(c, $"string_comparison.{function.Name}_comparison_parameter", Bind(function.Predicate, parameter.Body));
        }

        var start = 4;
        Where(c, "string_comparison.index_of_constant_start_index", r => r.Word.IndexOf("ALPHA", 4, StringComparison.OrdinalIgnoreCase) == 4);
        Where(c, "string_comparison.index_of_parameter_start_index", r => r.Word.IndexOf("ALPHA", start, StringComparison.OrdinalIgnoreCase) == 4);
    }

    private static Expression<Func<FunctionProbe, bool>> Bind(Expression<Func<FunctionProbe, StringComparison, bool>> template, Expression comparison)
        => Expression.Lambda<Func<FunctionProbe, bool>>(
            new ParameterReplacer(template.Parameters[1], comparison).Visit(template.Body), template.Parameters[0]);

    private sealed class ParameterReplacer(ParameterExpression parameter, Expression replacement) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == parameter ? replacement : node;
    }

    private static void AddRegex(Dictionary<string, ScalarFunctionCase> c)
    {
        var pattern = "^Al";
        var letter = "e";
        var replacement = "E";

        Where(c, "regex.is_match_constant_pattern", r => Regex.IsMatch(r.Text, "^Al"));
        Where(c, "regex.is_match_parameter_pattern", r => Regex.IsMatch(r.Text, pattern));
        Where(c, "regex.is_match_negated", r => !Regex.IsMatch(r.Text, "^Al"));
        Where(c, "regex.is_match_options_none", r => Regex.IsMatch(r.Text, "^Al", RegexOptions.None));
        // Without Singleline, a dot must not match the line break.
        Where(c, "regex.is_match_options_none/dot_excludes_line_break", r => Regex.IsMatch(r.Text, "^first.second$|^Al", RegexOptions.None));
        Where(c, "regex.is_match_ignore_case", r => Regex.IsMatch(r.Text, "^aL", RegexOptions.IgnoreCase));
        Where(c, "regex.is_match_ignore_case_negated", r => !Regex.IsMatch(r.Text, "^aL", RegexOptions.IgnoreCase));
        Where(c, "regex.is_match_multiline", r => Regex.IsMatch(r.Text, "^second", RegexOptions.Multiline));
        Where(c, "regex.is_match_singleline", r => Regex.IsMatch(r.Text, "^first.second$", RegexOptions.Singleline));
        Where(c, "regex.is_match_singleline_ignore_case", r => Regex.IsMatch(r.Text, "^FIRST.second$", RegexOptions.Singleline | RegexOptions.IgnoreCase));
        Where(c, "regex.is_match_ignore_pattern_whitespace", r => Regex.IsMatch(r.Text, "^ A l", RegexOptions.IgnorePatternWhitespace));
        Where(c, "regex.is_match_pattern_escaped", r => Regex.IsMatch(r.Text, "^Al|';"));
        // Upstream expects a refusal. Here a provider may refuse or return the right rows; the runner reports a refusal as untranslatable.
        Where(c, "regex.is_match_unsupported_option_throws", r => Regex.IsMatch(r.Text, "^Al", RegexOptions.RightToLeft));

        Where(c, "regex.count_constant_pattern", r => Regex.Count(r.Text, "e") == 1);
        Where(c, "regex.count_parameter_pattern", r => Regex.Count(r.Text, letter) == 1);
        Where(c, "regex.count_options_none", r => Regex.Count(r.Text, "e", RegexOptions.None) == 1);
        Where(c, "regex.count_ignore_case", r => Regex.Count(r.Text, "A", RegexOptions.IgnoreCase) == 2);
        Where(c, "regex.count_multiline", r => Regex.Count(r.Text, "^[a-z]", RegexOptions.Multiline) == 2);
        Where(c, "regex.count_singleline", r => Regex.Count(r.Text, "t.s", RegexOptions.Singleline) == 1);
        Where(c, "regex.count_singleline_ignore_case", r => Regex.Count(r.Text, "T.S", RegexOptions.Singleline | RegexOptions.IgnoreCase) == 1);
        Where(c, "regex.count_ignore_pattern_whitespace", r => Regex.Count(r.Text, "o n", RegexOptions.IgnorePatternWhitespace) == 1);
        Where(c, "regex.count_unsupported_option_throws", r => Regex.Count(r.Text, "e", RegexOptions.RightToLeft) == 1);

        // Every match is replaced, not just the first: "under_score" has two.
        Where(c, "regex.replace_constant_pattern", r => Regex.Replace(r.Text, "[er]", "-") == "und--_sco--");
        Where(c, "regex.replace_parameter_pattern", r => Regex.Replace(r.Text, letter, replacement) == "undEr_scorE");
        Where(c, "regex.replace_options_none", r => Regex.Replace(r.Text, "[er]", "-", RegexOptions.None) == "und--_sco--");
        Where(c, "regex.replace_ignore_case", r => Regex.Replace(r.Text, "A", "-", RegexOptions.IgnoreCase) == "-lph- one");
        Where(c, "regex.replace_multiline", r => Regex.Replace(r.Text, "^[a-z]", "-", RegexOptions.Multiline) == "-irst\n-econd");
        Where(c, "regex.replace_singleline", r => Regex.Replace(r.Text, "t.s", "-", RegexOptions.Singleline) == "firs-econd");
        Where(c, "regex.replace_singleline_ignore_case", r => Regex.Replace(r.Text, "T.S", "-", RegexOptions.Singleline | RegexOptions.IgnoreCase) == "firs-econd");
        Where(c, "regex.replace_ignore_pattern_whitespace", r => Regex.Replace(r.Text, "o n", "-", RegexOptions.IgnorePatternWhitespace) == "Alpha -e");
        Where(c, "regex.replace_unsupported_option_throws", r => Regex.Replace(r.Text, "[er]", "-", RegexOptions.RightToLeft) == "und--_sco--");
    }

    private static void AddNumbersAndConversions(Dictionary<string, ScalarFunctionCase> c)
    {
        var kind = FunctionKind.Second;
        var key = Guid.Parse("a1b2c3d4-0000-4000-8000-00000000000c");

        // Ranges, not equality: the last digit of a double function may differ between databases.
        Where(c, "math.abs_double", r => Math.Abs(r.Real) > 1.7 && Math.Abs(r.Real) < 1.8);
        Where(c, "math.acos", r => Math.Acos(r.Unit) > 1.04 && Math.Acos(r.Unit) < 1.05);
        Where(c, "math.ceiling_double", r => Math.Ceiling(r.Real) == -1);
        Where(c, "math.cos", r => Math.Cos(r.Real) > 0.31 && Math.Cos(r.Real) < 0.32);
        Where(c, "math.floor_double", r => Math.Floor(r.Real) == -2);
        Where(c, "math.log_with_base_argument_order", r => Math.Log(r.Number, 2) > 1.9 && Math.Log(r.Number, 2) < 2.1);
        Where(c, "math.pow_double", r => Math.Pow(r.Number, r.Number) > 26.9 && Math.Pow(r.Number, r.Number) < 27.1);
        Where(c, "math.round_double", r => Math.Round(r.Real) == 3);
        Where(c, "math.sin", r => Math.Sin(r.Real) > 0.94 && Math.Sin(r.Real) < 0.95);
        Where(c, "math.truncate_double", r => Math.Truncate(r.Real) == -1);

        Where(c, "byte_array.any", r => r.Bytes.Any());
        Where(c, "convert.char_to_integer", r => (int)r.Letter == 97);
        Where(c, "convert.integer_to_char", r => (char)r.LetterCode == 'a');
        Where(c, "convert.explicit_numeric_cast_and_string_concat", r => (ulong)r.Number + "x" == "3x");
        Where(c, "convert.to_int_and_tostring_projection", r => Convert.ToInt32(r.Digits) == 300);
        Where(c, "convert.to_string_on_scalar_types/int", r => r.Number.ToString() == "3");
        Where(c, "convert.to_string_on_scalar_types/long", r => ((long)r.Number).ToString() == "3");
        Where(c, "convert.to_string_on_scalar_types/bool", r => r.Flag.ToString() == "True");
        Where(c, "convert.to_string_on_scalar_types/guid", r => r.Key.ToString() == "a1b2c3d4-0000-4000-8000-00000000000c");
        Where(c, "enum.unmapped_int_cast_comparison", r => (int)r.Kind == (int)kind);
        Where(c, "enum.unmapped_parameter_cast_implicit", r => r.Kind == kind);
        Where(c, "guid.create_version7", r => Guid.CreateVersion7() != Guid.Empty && r.Number < 3);
        Where(c, "guid.new_guid", r => Guid.NewGuid() != Guid.Empty && r.Number < 3);
        Where(c, "guid.new_guid_compare_with_parameter", r => Guid.NewGuid() != key && r.Number < 3);
    }

    private static void AddDateTime(Dictionary<string, ScalarFunctionCase> c)
    {
        var years = 2;
        var now = DateTime.UtcNow;
        var tomorrow = DateTime.UtcNow.Date.AddDays(1);

        Where(c, "datetime.now_in_filter", r => r.Moment < DateTime.Now);
        Where(c, "datetime.utcnow_in_filter", r => r.Moment < DateTime.UtcNow);
        Where(c, "datetime.now_as_parameter", r => r.Moment < now);
        Where(c, "datetime.now_compared_to_constant", r => DateTime.Now > new DateTime(2020, 1, 1) && r.Number < 3);
        Where(c, "datetime.utcnow_compared_to_constant", r => DateTime.UtcNow > new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc) && r.Number < 3);
        Where(c, "datetime.now_date_comparison", r => r.Moment <= DateTime.Now.Date);
        Where(c, "datetime.today_add_days_comparison", r => r.Moment < DateTime.Today.AddDays(1));
        Where(c, "datetime.today_add_days_comparison/parameter", r => r.Moment < tomorrow);
        Where(c, "datetime.today_equality_and_date_comparisons", r => r.Moment.Date > DateTime.Today);
        Where(c, "datetime.add_methods/years", r => r.Moment.AddYears(1) == Utc(2001, 6, 15, 6, 7, 8, 0));
        Where(c, "datetime.add_methods/months", r => r.Moment.AddMonths(8) == Utc(2001, 2, 15, 6, 7, 8, 0));
        Where(c, "datetime.add_methods/days", r => r.Moment.AddDays(20) == Utc(2000, 7, 5, 6, 7, 8, 0));
        Where(c, "datetime.add_methods/hours", r => r.Moment.AddHours(20) == Utc(2000, 6, 16, 2, 7, 8, 0));
        Where(c, "datetime.add_methods/minutes", r => r.Moment.AddMinutes(55) == Utc(2000, 6, 15, 7, 2, 8, 0));
        Where(c, "datetime.add_methods/seconds", r => r.Moment.AddSeconds(-9) == Utc(2000, 6, 15, 6, 6, 59, 0));
        Where(c, "datetime.add_methods/milliseconds", r => r.Moment.AddMilliseconds(500) == Utc(2024, 1, 1, 0, 0, 0, 0));
        Where(c, "datetime.add_methods_nullable", r => r.MaybeMoment != null && r.MaybeMoment.Value.AddDays(20) == Utc(2000, 7, 5, 6, 7, 8, 0));
        Where(c, "datetime.add_days_fractional", r => r.Moment.AddDays(1.5) == Utc(2025, 1, 2, 12, 0, 0, 0));
        Where(c, "datetime.add_years_parameter", r => r.Moment.AddYears(years) == Utc(2002, 6, 15, 6, 7, 8, 0));
        Query(c, "datetime.add_days_correlated_subquery_argument", rows => rows
            .Where(r => r.Moment.AddDays(rows.Count(other => other.Number < r.Number)) == Utc(2025, 1, 3, 0, 0, 0, 0))
            .Select(r => (object)r.Number), isPredicate: true);
        Where(c, "datetime.year_of_add_years", r => r.Moment.AddYears(1).Year == 2001);
        Where(c, "datetime.millisecond_of_add_years", r => r.Moment.AddYears(1).Millisecond == 125);
        Where(c, "datetime.time_of_day_of_add_years", r => r.Moment.AddYears(1).TimeOfDay == new TimeSpan(6, 7, 8));
        Where(c, "datetime.date_part_members/month", r => r.Moment.Month == 2);
        Where(c, "datetime.date_part_members/day", r => r.Moment.Day == 15);
        Where(c, "datetime.date_part_members/minute", r => r.Moment.Minute == 45);
        Where(c, "datetime.date_part_members/second", r => r.Moment.Second == 30);
        Where(c, "datetime.date_part_members/millisecond", r => r.Moment.Millisecond == 500);
        Where(c, "datetime.component_properties/year", r => r.Moment.Year == 2024);
        Where(c, "datetime.component_properties/hour", r => r.Moment.Hour == 13);
        Where(c, "datetime.component_properties/day_of_year", r => r.Moment.DayOfYear == 60);
        Where(c, "datetime.component_properties/day_of_week", r => r.Moment.DayOfWeek == DayOfWeek.Sunday);
        Where(c, "datetime.component_properties_nullable", r => r.MaybeMoment != null && r.MaybeMoment.Value.DayOfYear == 1);
        Where(c, "datetime.date_component_in_filter", r => r.Moment.Date == Utc(2024, 2, 29, 0, 0, 0, 0));
        Where(c, "datetime.date_projection", r => r.Moment.Date == r.Moment);
        Query(c, "datetime.date_group_by_key", rows => rows
            .GroupBy(r => r.Moment.Date)
            .Select(group => (object)new { group.Key, Count = group.Count() }));
        Query(c, "datetime.nullable_date_group_by_key", rows => rows
            .Where(r => r.MaybeMoment != null)
            .GroupBy(r => r.MaybeMoment!.Value.Date)
            .Select(group => (object)new { group.Key, Count = group.Count() }));
        Where(c, "datetime.constructor_year_month_day", r => new DateTime(r.Moment.Year, r.Moment.Month, 1) == new DateTime(2024, 2, 1));
        Where(c, "datetime.constructor_with_time_components", r => new DateTime(r.Moment.Year, r.Moment.Month, 1, r.Moment.Hour, r.Moment.Minute, r.Moment.Second) == new DateTime(2024, 2, 1, 13, 45, 30));
        Where(c, "datetime.difference_days", r => (Utc(2024, 3, 2, 0, 0, 0, 0) - r.Moment).Days == 1);
        Where(c, "datetime.subtract_timespan", r => r.Moment - new TimeSpan(6, 7, 8) == Utc(2000, 6, 15, 0, 0, 0, 0));
        Where(c, "datetime.convert_time_by_system_time_zone_id", r => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(r.Moment, "America/New_York").Hour == 8);
    }

    private static void AddDateTimeOffset(Dictionary<string, ScalarFunctionCase> c)
    {
        var reference = new DateTimeOffset(2025, 1, 1, 0, 30, 0, TimeSpan.Zero);

        Where(c, "datetimeoffset.now", r => r.Stamp < DateTimeOffset.Now);
        Where(c, "datetimeoffset.utcnow", r => r.Stamp < DateTimeOffset.UtcNow);
        Where(c, "datetimeoffset.now_compared_to_constant", r => DateTimeOffset.Now > new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero) && r.Number < 3);
        Where(c, "datetimeoffset.utcnow_compared_to_constant", r => DateTimeOffset.UtcNow > new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero) && r.Number < 3);
        Where(c, "datetimeoffset.datetime_member", r => r.Stamp.DateTime > new DateTime(2024, 6, 1));
        Where(c, "datetimeoffset.utc_datetime_member", r => r.Stamp.UtcDateTime > new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        Where(c, "datetimeoffset.date_member_projection", r => r.Stamp.Date == new DateTime(2025, 1, 1));
        Where(c, "datetimeoffset.add_methods/years", r => r.Stamp.AddYears(1) == new DateTimeOffset(2001, 6, 15, 6, 7, 8, TimeSpan.Zero));
        Where(c, "datetimeoffset.add_methods/months", r => r.Stamp.AddMonths(8) == new DateTimeOffset(2001, 2, 15, 6, 7, 8, TimeSpan.Zero));
        Where(c, "datetimeoffset.add_methods/days", r => r.Stamp.AddDays(20) == new DateTimeOffset(2000, 7, 5, 6, 7, 8, TimeSpan.Zero));
        Where(c, "datetimeoffset.add_methods/hours", r => r.Stamp.AddHours(20) == new DateTimeOffset(2000, 6, 16, 2, 7, 8, TimeSpan.Zero));
        Where(c, "datetimeoffset.add_methods/minutes", r => r.Stamp.AddMinutes(55) == new DateTimeOffset(2000, 6, 15, 7, 2, 8, TimeSpan.Zero));
        Where(c, "datetimeoffset.add_methods/seconds", r => r.Stamp.AddSeconds(-9) == new DateTimeOffset(2000, 6, 15, 6, 6, 59, TimeSpan.Zero));
        Where(c, "datetimeoffset.add_methods/milliseconds", r => r.Stamp.AddMilliseconds(500) == new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Where(c, "datetimeoffset.add_methods_nullable", r => r.MaybeStamp != null && r.MaybeStamp.Value.AddDays(20) == new DateTimeOffset(2000, 7, 5, 6, 7, 8, TimeSpan.Zero));
        Where(c, "datetimeoffset.add_days_fractional", r => r.Stamp.AddDays(1.5) == new DateTimeOffset(2025, 1, 2, 12, 0, 0, TimeSpan.Zero));
        Where(c, "datetimeoffset.component_properties/year", r => r.Stamp.Year == 2024);
        Where(c, "datetimeoffset.component_properties/month", r => r.Stamp.Month == 2);
        Where(c, "datetimeoffset.component_properties/hour", r => r.Stamp.Hour == 13);
        Where(c, "datetimeoffset.component_properties/day_of_year", r => r.Stamp.DayOfYear == 60);
        Where(c, "datetimeoffset.component_properties/day_of_week", r => r.Stamp.DayOfWeek == DayOfWeek.Sunday);
        Where(c, "datetimeoffset.component_properties_nullable", r => r.MaybeStamp != null && r.MaybeStamp.Value.DayOfYear == 1);
        Where(c, "datetimeoffset.subtraction_compared_to_timespan", r => reference - r.Stamp == TimeSpan.FromMinutes(30));
    }

    private static void AddDateOnlyAndTimeSpan(Dictionary<string, ScalarFunctionCase> c)
    {
        var day = new DateOnly(2025, 1, 1);
        var dayNumber = day.DayNumber;

        Where(c, "dateonly.day_number", r => r.Day.DayNumber == dayNumber);
        Where(c, "dateonly.day_number_subtraction", r => r.Day.DayNumber - day.DayNumber == -1 || r.Day.DayNumber - day.DayNumber == 0);
        Where(c, "dateonly.day_number_from_datetime_today", r => DateOnly.FromDateTime(DateTime.Today).DayNumber - r.Day.DayNumber > 0);
        Where(c, "dateonly.from_day_number", r => DateOnly.FromDayNumber(dayNumber + r.Number) == new DateOnly(2025, 1, 4));
        Where(c, "dateonly.from_datetime", r => DateOnly.FromDateTime(r.Moment) == new DateOnly(2024, 2, 29));
        Where(c, "dateonly.to_datetime_midnight", r => r.Day.ToDateTime(TimeOnly.MinValue) == new DateTime(2025, 1, 1));
        Where(c, "dateonly.to_datetime_with_time", r => r.Day.ToDateTime(new TimeOnly(21, 5, 19)) == new DateTime(2025, 1, 1, 21, 5, 19));
        Where(c, "dateonly.add_methods_projection/days", r => r.Day.AddDays(1) == new DateOnly(2024, 3, 1));
        Where(c, "dateonly.add_methods_projection/months", r => r.Day.AddMonths(8) == new DateOnly(2001, 2, 15));
        Where(c, "dateonly.add_methods_projection/years", r => r.Day.AddYears(1) == new DateOnly(2001, 6, 15));
        Where(c, "dateonly.add_years_then_add_months", r => r.Day.AddYears(1).AddMonths(1) == new DateOnly(2001, 7, 15));
        Where(c, "dateonly.add_years_then_year", r => r.Day.AddYears(1).Year == 2001);
        Where(c, "timeonly.from_datetime", r => TimeOnly.FromDateTime(r.Moment) == new TimeOnly(6, 7, 8));
        Where(c, "timespan.total_days", r => r.Span.TotalDays == 0.5);
        Where(c, "timespan.total_hours", r => r.Span.TotalHours == 1.5);
        Where(c, "timespan.total_minutes", r => r.Span.TotalMinutes == 15);
        Where(c, "timespan.total_seconds", r => r.Span.TotalSeconds == 45);
        Where(c, "timespan.total_milliseconds", r => r.Span.TotalMilliseconds == 7_200_500);
    }
}

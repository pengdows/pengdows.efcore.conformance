using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace pengdows.efcore.conformance.Completeness.Tests;

/// <summary>
///     The black-box rules the banned-API analyzer can't express. tests/BannedSymbols.txt covers the rest at build time.
/// </summary>
public class BlackBoxSuiteTests
{
    private static readonly string[] Suites = ["pengdows.efcore.conformance.EF10.Relational", "pengdows.efcore.conformance.MySql.Behavior"];

    public static TheoryData<string> SuiteNames => new(Suites);

    [Theory]
    [MemberData(nameof(SuiteNames))]
    public void A_suite_sets_command_text_but_never_reads_it(string suite)
    {
        Assert.Empty(Violations(suite, line => ReadsCommandText(line)));
    }

    [Theory]
    [MemberData(nameof(SuiteNames))]
    public void A_suite_imports_the_banned_symbols(string suite)
    {
        Assert.Contains("../BlackBox.props", File.ReadAllText(Path.Combine(TestsRoot(), suite, suite + ".csproj")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Commands.Add(command.CommandText);", true)]
    [InlineData("if (command.CommandText == expected)", true)]
    [InlineData("command.CommandText = \"SELECT 1\";", false)]
    [InlineData("command.CommandText += \" WHERE 1 = 1\";", false)]
    public void Reading_command_text_is_told_apart_from_setting_it(string line, bool reads)
    {
        Assert.Equal(reads, ReadsCommandText(line));
    }

    private static bool ReadsCommandText(string line) => Regex.IsMatch(line, @"\.CommandText\b(?!\s*\+?=(?!=))");

    private static string[] Violations(string suite, Func<string, bool> violates)
    {
        var directory = Path.Combine(TestsRoot(), suite);
        var files = Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(file => !Path.GetRelativePath(directory, file).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .ToArray();
        Assert.NotEmpty(files);
        return files.SelectMany(file => File.ReadLines(file)
                .Select((line, index) => (line, index))
                .Where(item => violates(item.line))
                .Select(item => $"{Path.GetFileName(file)}:{item.index + 1}: {item.line.Trim()}"))
            .ToArray();
    }

    private static string TestsRoot([CallerFilePath] string path = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, ".."));
}

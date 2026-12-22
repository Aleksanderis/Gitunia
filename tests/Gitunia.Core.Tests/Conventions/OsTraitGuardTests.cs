using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace Gitunia.Core.Tests.Conventions;

/// <summary>
/// Keeps the logic mark honest (#637, #1607): a file marked <c>Os=Independent</c> runs on Linux only, so it must not
/// depend on the system it runs on. Real git is fine there when it only checks our logic. That every class carries a
/// mark is checked per project by <c>OsTraitMarkTests</c>.
/// </summary>
[Trait("Os", "Independent")]
public sealed partial class OsTraitGuardTests
{
    private const string Marker = "[Trait(\"Os\", \"Independent\")]";

    [GeneratedRegex(@"OperatingSystem\.|RuntimeInformation|FileSystemWatcher|new RepositoryWatcher\b|SymbolicLink|UnixFileMode")]
    private static partial Regex OsDependentApi();

    [GeneratedRegex(@"\bpartial class (\w+)")]
    private static partial Regex PartialClass();

    [Fact]
    public void GivenFilesMarkedOsIndependent_WhenScanningTheirSource_ThenNoneDependsOnTheSystem()
    {
        var offenders = MarkedFiles()
            .Where(file => Path.GetFileName(file) != $"{nameof(OsTraitGuardTests)}.cs")
            .Select(file => (file, match: OsDependentApi().Match(File.ReadAllText(file))))
            .Where(entry => entry.match.Success)
            .Select(entry => $"{entry.file}: {entry.match.Value}")
            .ToList();

        Assert.True(offenders.Count == 0, $"Marked Os=Independent but depends on the system: {string.Join("; ", offenders)}");
    }

    [Fact]
    public void GivenThePlatformTestProject_WhenScanningForTheLogicMark_ThenNothingIsMarked()
    {
        var separator = Path.DirectorySeparatorChar;

        Assert.DoesNotContain(MarkedFiles(), file => file.Contains($"{separator}Gitunia.Platform.Tests{separator}", StringComparison.Ordinal));
    }

    private static List<string> MarkedFiles()
    {
        var root = typeof(OsTraitGuardTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "RepoRoot")?.Value ?? string.Empty;
        var directory = Path.Combine(root, "tests");
        Assert.True(Directory.Exists(directory), $"Test folder not found: {directory}");
        var separator = Path.DirectorySeparatorChar;
        var generated = new[] { $"{separator}obj{separator}", $"{separator}bin{separator}" };

        var sources = Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(file => !generated.Any(file.Contains))
            .Select(file => (file, text: File.ReadAllText(file)))
            .ToList();
        var marked = sources.Where(source => source.text.Contains(Marker, StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(marked);

        // The mark on one part of a partial class covers its other parts.
        var parts = marked.SelectMany(source => PartialClasses(source.file, source.text)).ToHashSet();
        return
        [
            .. sources
                .Where(source => source.text.Contains(Marker, StringComparison.Ordinal) || PartialClasses(source.file, source.text).Any(parts.Contains))
                .Select(source => source.file),
        ];
    }

    private static IEnumerable<(string? Folder, string Name)> PartialClasses(string file, string text) =>
        PartialClass().Matches(text).Select(match => (Path.GetDirectoryName(file), match.Groups[1].Value));
}

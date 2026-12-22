using System.Reflection;
using Xunit;
using Xunit.v3;

#pragma warning disable IL2026, IL2070 // Reflection is fine in tests; they are never trimmed.

namespace Gitunia.Tests.Common;

/// <summary>
/// Every test class says where it runs (#1607): <c>Os=Independent</c> (logic, Linux only) or <c>Os=Platform</c> (every
/// system). Linked into every test project by <c>tests/Directory.Build.props</c>, so a project with an unmarked class fails.
/// </summary>
[Trait("Os", "Platform")]
public sealed class OsTraitMarkTests
{
    [Fact]
    public void GivenTheTestClassesOfThisProject_WhenReadingTheirOsMarks_ThenEachClassHasExactlyOne()
    {
        var offenders = typeof(OsTraitMarkTests).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && TestMethods(type).Any())
            .Select(type => (type, marks: OsMarks(type)))
            .Where(entry => entry.marks is not (["Independent"] or ["Platform"]))
            .Select(entry => $"{entry.type.FullName} [{string.Join(", ", entry.marks)}]")
            .ToList();

        Assert.True(
            offenders.Count == 0,
            $"Mark with [Trait(\"Os\", \"Independent\")] or [Trait(\"Os\", \"Platform\")] (testing skill): {string.Join("; ", offenders)}");
    }

    [Fact]
    public void GivenTheTestMethodsOfThisProject_WhenReadingTheirTraits_ThenNoneCarriesAnOsMarkOfItsOwn()
    {
        var offenders = typeof(OsTraitMarkTests).Assembly.GetTypes()
            .SelectMany(TestMethods)
            .Where(method => OsMarks(method).Length > 0)
            .Select(method => $"{method.DeclaringType?.FullName}.{method.Name}")
            .ToList();

        Assert.True(offenders.Count == 0, $"The Os mark belongs on the class: {string.Join("; ", offenders)}");
    }

    private static IEnumerable<MethodInfo> TestMethods(Type type) =>
        type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
            .Where(method => method.GetCustomAttributes(inherit: true).OfType<IFactAttribute>().Any());

    private static string[] OsMarks(MemberInfo member) =>
    [
        .. member.GetCustomAttributes(inherit: true)
            .OfType<ITraitAttribute>()
            .SelectMany(attribute => attribute.GetTraits())
            .Where(trait => trait.Key == "Os")
            .Select(trait => trait.Value),
    ];
}

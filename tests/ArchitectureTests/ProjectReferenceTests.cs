using System.Xml.Linq;

namespace DocumentIntelligence.ArchitectureTests;

/// <summary>
/// Checks the project graph itself. This catches a forbidden reference even before any
/// type uses it, because the compiler drops unused assembly references from the output.
/// </summary>
public sealed class ProjectReferenceTests
{
    public static TheoryData<string> ProductionProjects =>
        [.. Layers.AllowedProjectReferences.Keys];

    [Theory]
    [MemberData(nameof(ProductionProjects))]
    public void Project_references_only_the_layers_it_is_allowed_to(string project)
    {
        var forbidden = FindForbiddenReferences(project, ReadProjectReferences(project));

        Assert.True(
            forbidden.Length == 0,
            $"{project} must not reference {string.Join(", ", forbidden)} (ADR 0002).");
    }

    /// <summary>
    /// Domain referencing Infrastructure would also form a project cycle that breaks the build,
    /// so this proves the rule itself catches it, independently of the build.
    /// </summary>
    [Fact]
    public void Rule_flags_domain_referencing_infrastructure()
    {
        var forbidden = FindForbiddenReferences(Layers.Domain, [Layers.Infrastructure]);

        Assert.Equal([Layers.Infrastructure], forbidden);
    }

    [Fact]
    public void Every_production_project_has_a_layer_rule()
    {
        var projects = Directory
            .EnumerateFiles(RepositoryLayout.SourceFolder, "*.csproj", SearchOption.AllDirectories)
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .ToArray();

        var withoutRule = projects
            .Where(p => !Layers.AllowedProjectReferences.ContainsKey(p))
            .ToArray();

        Assert.True(
            withoutRule.Length == 0,
            $"Add a rule to {nameof(Layers)}.{nameof(Layers.AllowedProjectReferences)} for: {string.Join(", ", withoutRule)}.");
    }

    private static string[] FindForbiddenReferences(string project, IEnumerable<string> referenced) =>
        referenced.Except(Layers.AllowedProjectReferences[project], StringComparer.Ordinal).ToArray();

    private static string[] ReadProjectReferences(string project)
    {
        var path = Path.Combine(RepositoryLayout.SourceFolder, project, $"{project}.csproj");
        var document = XDocument.Load(path);

        return document
            .Descendants("ProjectReference")
            .Select(e => e.Attribute("Include")?.Value)
            .OfType<string>()
            .Select(include => Path.GetFileNameWithoutExtension(include.Replace('\\', '/')))
            .ToArray();
    }
}

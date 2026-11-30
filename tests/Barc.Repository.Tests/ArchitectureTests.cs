using System.Xml.Linq;

namespace Barc.Repository.Tests;

/// <summary>Dependency rules from ADR-0003: the core stays free of packages and of other BARC assemblies.</summary>
public sealed class ArchitectureTests
{
    [Fact]
    public void Barc_core_has_no_package_or_project_references()
    {
        var project = XDocument.Load(RepositoryFiles.Combine("src", "Barc.Core", "Barc.Core.csproj"));
        Assert.Empty(project.Descendants("PackageReference"));
        Assert.Empty(project.Descendants("ProjectReference"));
    }

    [Theory]
    [InlineData("Barc.Configuration", new[] { "Barc.Core" })]
    [InlineData("Barc.Persistence.Sqlite", new[] { "Barc.Core" })]
    public void Adapters_reference_only_the_core(string name, string[] allowed)
    {
        var project = XDocument.Load(RepositoryFiles.Combine("src", name, name + ".csproj"));
        var references = project.Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value.Replace('\\', '/')))
            .ToList();
        Assert.All(references, r => Assert.Contains(r, allowed));
    }
}

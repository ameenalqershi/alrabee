using System.Xml.Linq;

namespace AlRabee.ArchitectureTests;

public sealed class ProjectDependencyTests
{
    [Theory]
    [InlineData("Domain", "")]
    [InlineData("Application", "AlRabee.Domain")]
    [InlineData("Infrastructure", "AlRabee.Application")]
    [InlineData("Api", "AlRabee.Application,AlRabee.Infrastructure")]
    public void Project_references_match_approved_layer_boundaries(string layer, string allowed)
    {
        var root = FindRoot();
        var name = "AlRabee." + layer;
        var path = Path.Combine(root, "backend", "src", name, name + ".csproj");
        var references = XDocument.Load(path).Descendants("ProjectReference")
            .Select(item => Path.GetFileNameWithoutExtension(item.Attribute("Include")!.Value.Replace('\\', '/')))
            .OrderBy(value => value, StringComparer.Ordinal).ToArray();
        var expected = allowed.Split(',', StringSplitOptions.RemoveEmptyEntries).OrderBy(value => value, StringComparer.Ordinal).ToArray();
        Assert.Equal(expected, references);
    }

    [Fact]
    public void Domain_has_no_framework_or_package_dependencies()
    {
        var path = Path.Combine(FindRoot(), "backend", "src", "AlRabee.Domain", "AlRabee.Domain.csproj");
        var xml = XDocument.Load(path);
        Assert.Empty(xml.Descendants("PackageReference"));
        Assert.Empty(xml.Descendants("FrameworkReference"));
    }

    [Fact]
    public void Domain_assembly_does_not_reference_outer_layers()
    {
        var names = typeof(AlRabee.Domain.Common.Error).Assembly.GetReferencedAssemblies().Select(a => a.Name!);
        Assert.DoesNotContain(names, name => name.StartsWith("AlRabee.", StringComparison.Ordinal));
        Assert.DoesNotContain(names, name => name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "backend", "AlRabee.sln")))
                return directory.FullName;
            directory = directory.Parent;
        }
        throw new InvalidOperationException("Cannot locate repository root.");
    }
}

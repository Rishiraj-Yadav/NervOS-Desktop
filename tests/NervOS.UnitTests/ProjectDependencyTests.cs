using System.Xml.Linq;
using Xunit;

namespace NervOS.UnitTests;

public class ProjectDependencyTests
{
    [Theory]
    [InlineData("Core")]
    [InlineData("Application", "Core")]
    [InlineData("Infrastructure", "Application", "Core")]
    [InlineData("Desktop", "Application", "Infrastructure")]
    public void DirectReferencesMatchArchitecture(string project, params string[] dependencies)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "NervOS.Desktop.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        string ProjectPath(string name) =>
            Path.Combine(root.FullName, "src", $"NervOS.{name}", $"NervOS.{name}.csproj");

        var path = ProjectPath(project);
        var references = XDocument.Load(path).Descendants("ProjectReference")
            .Select(item => Path.GetFullPath(item.Attribute("Include")!.Value, Path.GetDirectoryName(path)!));

        Assert.Equal(dependencies.Select(ProjectPath).Order(), references.Order());
    }
}

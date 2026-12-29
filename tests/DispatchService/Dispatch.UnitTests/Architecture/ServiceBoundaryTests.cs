using System.Xml.Linq;

namespace Dispatch.UnitTests.Architecture;

/// <summary>Checks that services stay separate, as ADR 0006 describes: a folder in src/ is a service.</summary>
public class ServiceBoundaryTests
{
    // Has nothing but the messages between services.
    private const string SharedFolder = "Contracts";

    [Fact]
    public void Projects_References_StayInsideTheirOwnService()
    {
        // Arrange
        string source = Path.Combine(FindRepository(), "src");
        string[] projects = Directory.GetFiles(source, "*.csproj", SearchOption.AllDirectories);

        // Act
        string[] wrongReferences =
        [
            .. from project in projects
               from reference in FindReferences(project)
               let service = FindService(source, reference)
               where service != FindService(source, project) && service != SharedFolder
               select $"{Path.GetFileName(project)} -> {Path.GetFileName(reference)}",
        ];

        // Assert
        Assert.NotEmpty(projects);
        Assert.Empty(wrongReferences);
    }

    private static IEnumerable<string> FindReferences(string project) =>
        XDocument.Load(project)
            .Descendants("ProjectReference")
            .Select(reference => reference.Attribute("Include")!.Value.Replace('\\', '/'))
            .Select(path => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(project)!, path)));

    private static string FindService(string source, string project) =>
        Path.GetRelativePath(source, project).Split(Path.DirectorySeparatorChar)[0];

    private static string FindRepository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Dispatch.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("Dispatch.slnx isn't in a folder above the tests.");
        }

        return folder.FullName;
    }
}

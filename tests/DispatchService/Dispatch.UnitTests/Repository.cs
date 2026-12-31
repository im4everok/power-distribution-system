namespace Dispatch.UnitTests;

/// <summary>Finds the files of the repository that these tests check.</summary>
internal static class Repository
{
    /// <summary>The root folder.</summary>
    public static string Folder { get; } = Find();

    private static string Find()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Dispatch.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("Dispatch.slnx isn't in a folder above the tests.");
        }

        return folder.FullName;
    }
}

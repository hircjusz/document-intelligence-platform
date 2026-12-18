namespace DocumentIntelligence.ArchitectureTests;

internal static class RepositoryLayout
{
    public const string SolutionFileName = "DocumentIntelligence.slnx";

    /// <summary>
    /// Walks up from the test output folder to the folder that holds the solution file.
    /// </summary>
    public static DirectoryInfo FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, SolutionFileName)))
        {
            directory = directory.Parent;
        }

        return directory ?? throw new InvalidOperationException(
            $"Could not find {SolutionFileName} above {AppContext.BaseDirectory}.");
    }

    public static string SourceFolder => Path.Combine(FindRoot().FullName, "src");
}

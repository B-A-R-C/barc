using Barc.Configuration.Diagnostics;

namespace Barc.Configuration.Tests;

internal static class TestSupport
{
    public static string RepositoryRoot { get; } = FindRepositoryRoot();

    public static ConfigurationLoadResult Load(string yaml) => ConfigurationLoader.LoadText(yaml);

    public static ConfigurationDiagnostic SingleError(ConfigurationLoadResult result, string code)
    {
        Assert.False(result.IsValid, "Expected the configuration to be invalid.");
        return Assert.Single(result.Diagnostics, d => d.Code == code && d.Severity == DiagnosticSeverity.Error);
    }

    public static void AssertValid(ConfigurationLoadResult result) =>
        Assert.True(
            result.IsValid,
            "Expected a valid configuration, got: " + string.Join("; ", result.Diagnostics.Select(d => $"{d.Code} {d.Path} {d.Message}")));

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Barc.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root (Barc.slnx) not found.");
    }
}

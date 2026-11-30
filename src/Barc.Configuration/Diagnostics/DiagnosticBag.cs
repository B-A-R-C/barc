namespace Barc.Configuration.Diagnostics;

/// <summary>Collects diagnostics and resolves source locations from dotted node paths.</summary>
internal sealed class DiagnosticBag(IReadOnlyDictionary<string, SourceLocation> locations)
{
    private readonly List<ConfigurationDiagnostic> _items = [];

    public IReadOnlyList<ConfigurationDiagnostic> Items => _items;

    public bool HasErrors => _items.Exists(d => d.Severity == DiagnosticSeverity.Error);

    public void Add(ConfigurationDiagnostic diagnostic) => _items.Add(diagnostic);

    public void Error(string code, string path, string message) => Report(code, DiagnosticSeverity.Error, path, message);

    public void Warning(string code, string path, string message) => Report(code, DiagnosticSeverity.Warning, path, message);

    private void Report(string code, DiagnosticSeverity severity, string path, string message) =>
        _items.Add(new ConfigurationDiagnostic(code, severity, message, path, Resolve(path)));

    /// <summary>Finds the location of <paramref name="path"/> or of its nearest ancestor that has one.</summary>
    private SourceLocation? Resolve(string path)
    {
        var candidate = path;
        while (candidate.Length > 0)
        {
            if (locations.TryGetValue(candidate, out var location))
            {
                return location;
            }

            var cut = Math.Max(candidate.LastIndexOf('.'), candidate.LastIndexOf('['));
            candidate = cut > 0 ? candidate[..cut] : string.Empty;
        }

        return null;
    }
}

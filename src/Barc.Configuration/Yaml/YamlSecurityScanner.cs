using System.Globalization;
using Barc.Configuration.Diagnostics;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace Barc.Configuration.Yaml;

/// <summary>
/// Streams the YAML event sequence of untrusted configuration before deserialization and rejects constructs
/// that are not needed for configuration but enable attacks or hide values: anchors and aliases (expansion,
/// value indirection), explicit tags (type confusion), duplicate keys (shadowed values), complex keys, multiple
/// documents and excessive nesting. It also flags scalar values that look like credentials and records the
/// source location of every node so semantic diagnostics can point at a line and column.
/// </summary>
internal static class YamlSecurityScanner
{
    /// <summary>Maximum nesting depth of mappings and sequences.</summary>
    public const int MaxDepth = 16;

    public static ScanResult Scan(string text)
    {
        var diagnostics = new List<ConfigurationDiagnostic>();
        var locations = new Dictionary<string, SourceLocation>(StringComparer.Ordinal);
        var frames = new Stack<Frame>();
        var documents = 0;

        try
        {
            var parser = new Parser(new StringReader(text));
            while (parser.MoveNext())
            {
                var current = parser.Current!;
                switch (current)
                {
                    case DocumentStart when ++documents > 1:
                        diagnostics.Add(Error(DiagnosticCodes.InvalidDocumentStructure, "Only a single YAML document is permitted.", current.Start));
                        return new ScanResult(diagnostics, locations);

                    case AnchorAlias alias:
                        diagnostics.Add(Error(DiagnosticCodes.AnchorsNotPermitted, $"YAML aliases ('*{alias.Value}') are not permitted in BARC configuration.", alias.Start));
                        return new ScanResult(diagnostics, locations);

                    case NodeEvent node:
                        if (!CheckNode(node, frames, locations, diagnostics))
                        {
                            return new ScanResult(diagnostics, locations);
                        }

                        break;

                    case MappingEnd or SequenceEnd:
                        frames.Pop();
                        break;
                }
            }
        }
        catch (YamlException ex)
        {
            diagnostics.Add(Error(DiagnosticCodes.YamlSyntax, $"Invalid YAML: {ex.Message}", ex.Start));
        }

        return new ScanResult(diagnostics, locations);
    }

    private static bool CheckNode(NodeEvent node, Stack<Frame> frames, Dictionary<string, SourceLocation> locations, List<ConfigurationDiagnostic> diagnostics)
    {
        if (!node.Anchor.IsEmpty)
        {
            diagnostics.Add(Error(DiagnosticCodes.AnchorsNotPermitted, $"YAML anchors ('&{node.Anchor}') are not permitted in BARC configuration.", node.Start));
            return false;
        }

        if (!node.Tag.IsEmpty)
        {
            diagnostics.Add(Error(DiagnosticCodes.TagsNotPermitted, $"Explicit YAML tags ('{node.Tag}') are not permitted in BARC configuration.", node.Start));
            return false;
        }

        // Determine the path of this node relative to its parent.
        string path;
        if (frames.Count == 0)
        {
            if (node is not MappingStart)
            {
                diagnostics.Add(Error(DiagnosticCodes.InvalidDocumentStructure, "The configuration root must be a mapping.", node.Start));
                return false;
            }

            path = string.Empty;
        }
        else
        {
            var parent = frames.Peek();
            if (parent.IsMapping && parent.ExpectKey)
            {
                if (node is not Scalar key)
                {
                    diagnostics.Add(Error(DiagnosticCodes.SchemaMismatch, "Mapping keys must be plain scalars.", node.Start));
                    return false;
                }

                if (key.Value == "<<")
                {
                    diagnostics.Add(Error(DiagnosticCodes.AnchorsNotPermitted, "YAML merge keys ('<<') are not permitted in BARC configuration.", key.Start));
                    return false;
                }

                var keyPath = Join(parent.Path, key.Value);
                if (!parent.Keys!.Add(key.Value))
                {
                    diagnostics.Add(Error(DiagnosticCodes.DuplicateKey, $"Duplicate key '{key.Value}'.", key.Start, keyPath));
                    return false;
                }

                locations[keyPath] = ToLocation(key.Start);
                parent.ExpectKey = false;
                parent.PendingKeyPath = keyPath;
                return true;
            }

            if (parent.IsMapping)
            {
                path = parent.PendingKeyPath!;
                parent.ExpectKey = true;
            }
            else
            {
                path = string.Create(CultureInfo.InvariantCulture, $"{parent.Path}[{parent.NextIndex++}]");
                locations[path] = ToLocation(node.Start);
            }
        }

        switch (node)
        {
            case MappingStart:
            case SequenceStart:
                if (frames.Count >= MaxDepth)
                {
                    diagnostics.Add(Error(DiagnosticCodes.NestingTooDeep, $"Nesting deeper than {MaxDepth} levels is not permitted.", node.Start, path));
                    return false;
                }

                frames.Push(new Frame(path, node is MappingStart));
                break;

            case Scalar value when SecretPatterns.LooksLikeSecret(value.Value):
                diagnostics.Add(Error(
                    DiagnosticCodes.PossibleSecret,
                    "This value looks like a credential. Never store secrets in repository configuration; configure provider credentials in the controller environment instead.",
                    value.Start,
                    path));
                break;
        }

        return true;
    }

    private static string Join(string parent, string key) => parent.Length == 0 ? key : $"{parent}.{key}";

    private static SourceLocation ToLocation(Mark mark) => new(mark.Line, mark.Column);

    private static ConfigurationDiagnostic Error(string code, string message, Mark mark, string? path = null) =>
        new(code, DiagnosticSeverity.Error, message, path, ToLocation(mark));

    private sealed class Frame(string path, bool isMapping)
    {
        public string Path { get; } = path;

        public bool IsMapping { get; } = isMapping;

        public bool ExpectKey { get; set; } = true;

        public string? PendingKeyPath { get; set; }

        public int NextIndex { get; set; }

        public HashSet<string>? Keys { get; } = isMapping ? new HashSet<string>(StringComparer.Ordinal) : null;
    }
}

/// <summary>The result of <see cref="YamlSecurityScanner.Scan"/>.</summary>
/// <param name="Diagnostics">Diagnostics found while scanning.</param>
/// <param name="Locations">Source location of every node, keyed by dotted path.</param>
internal sealed record ScanResult(IReadOnlyList<ConfigurationDiagnostic> Diagnostics, IReadOnlyDictionary<string, SourceLocation> Locations);

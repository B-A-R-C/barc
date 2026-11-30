using System.Text.RegularExpressions;

namespace Barc.Repository.Tests;

/// <summary>Every relative link in the repository's Markdown must point to an existing file (and anchor, where checkable).</summary>
public sealed partial class DocumentationLinkTests
{
    [Fact]
    public void Relative_links_resolve()
    {
        var broken = new List<string>();
        foreach (var file in RepositoryFiles.MarkdownFiles())
        {
            var text = StripCode(File.ReadAllText(file));
            foreach (Match match in Link().Matches(text))
            {
                var target = match.Groups["target"].Value.Trim();
                if (target.Length == 0 || target.StartsWith('#') || Uri.TryCreate(target, UriKind.Absolute, out _))
                {
                    continue;
                }

                var hash = target.IndexOf('#', StringComparison.Ordinal);
                var pathPart = hash >= 0 ? target[..hash] : target;
                var anchor = hash >= 0 ? target[(hash + 1)..] : null;
                var resolved = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, Uri.UnescapeDataString(pathPart)));
                if (!File.Exists(resolved) && !Directory.Exists(resolved))
                {
                    broken.Add($"{RepositoryFiles.Relative(file)}: {target}");
                    continue;
                }

                if (anchor is not null && resolved.EndsWith(".md", StringComparison.Ordinal) && !Anchors(resolved).Contains(anchor))
                {
                    broken.Add($"{RepositoryFiles.Relative(file)}: {target} (anchor not found)");
                }
            }
        }

        Assert.True(broken.Count == 0, "Broken links:\n" + string.Join("\n", broken));
    }

    [Fact]
    public void Every_document_in_docs_carries_a_status_or_is_an_index()
    {
        var exempt = new[] { "docs/decisions/", "docs/roadmap/tasks/", "docs/product/glossary.md", "docs/README.md" };
        var missing = RepositoryFiles.MarkdownFiles()
            .Select(RepositoryFiles.Relative)
            .Where(path => path.StartsWith("docs/", StringComparison.Ordinal) && !exempt.Any(e => path.StartsWith(e, StringComparison.Ordinal)))
            .Where(path => !File.ReadAllText(RepositoryFiles.Combine(path)).Contains("**Status:**", StringComparison.Ordinal))
            .ToList();
        Assert.True(missing.Count == 0, "Documents without a status line:\n" + string.Join("\n", missing));
    }

    private static HashSet<string> Anchors(string markdownFile)
    {
        var anchors = new HashSet<string>(StringComparer.Ordinal);
        var text = File.ReadAllText(markdownFile);
        foreach (Match explicitAnchor in ExplicitAnchor().Matches(text))
        {
            anchors.Add(explicitAnchor.Groups[1].Value);
        }

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (Match heading in Heading().Matches(StripCode(text)))
        {
            // GitHub's slug: lowercase, drop punctuation except '-' and '_', spaces become '-'.
            var slug = new string([.. heading.Groups[1].Value.Trim().ToLowerInvariant()
                .Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_')
                .Select(c => c == ' ' ? '-' : c)]);
            var n = counts.GetValueOrDefault(slug);
            anchors.Add(n == 0 ? slug : $"{slug}-{n}");
            counts[slug] = n + 1;
        }

        return anchors;
    }

    private static string StripCode(string text) => InlineCode().Replace(FencedCode().Replace(text, string.Empty), string.Empty);

    [GeneratedRegex(@"(?<!!)\[[^\]]*\]\((?<target>[^)\s]+)(\s+""[^""]*"")?\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"^#{1,6}\s+(.+?)\s*#*\s*$", RegexOptions.Multiline)]
    private static partial Regex Heading();

    [GeneratedRegex(@"<a\s+id=""([^""]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex ExplicitAnchor();

    [GeneratedRegex(@"^\s*(```|~~~).*?^\s*\1", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex FencedCode();

    [GeneratedRegex(@"`[^`\n]*`")]
    private static partial Regex InlineCode();
}

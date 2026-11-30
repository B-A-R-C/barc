using System.Diagnostics;
using System.Globalization;
using System.Text;
using Barc.Core.Paths;

namespace Barc.Core.Tests.Paths;

public sealed class PathPatternTests
{
    public static TheoryData<string, string, bool> Conformance()
    {
        var data = new TheoryData<string, string, bool>();
        foreach (var line in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Paths", "glob-conformance.txt")))
        {
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var parts = line.Split('\t');
            Assert.Equal(3, parts.Length);
            data.Add(parts[0], Unescape(parts[1]), bool.Parse(parts[2]));
        }

        return data;
    }

    [Fact]
    public void Conformance_corpus_is_substantial() => Assert.True(Conformance().Count >= 60);

    [Theory]
    [MemberData(nameof(Conformance))]
    public void Conformance_corpus(string pattern, string path, bool expected) =>
        Assert.Equal(expected, PathPattern.Compile(pattern).IsMatch(RepositoryPath.Create(path)));

    [Theory]
    [InlineData("[a]", "character classes")]
    [InlineData("src/[!x]*", "character classes")]
    [InlineData("{a,b}", "brace")]
    [InlineData("a**b", "whole segment")]
    [InlineData("src/**.cs", "whole segment")]
    [InlineData("dir/", "trailing")]
    [InlineData("\\*", "backslash")]
    [InlineData("src\\app", "backslash")]
    [InlineData("/etc/**", "relative")]
    [InlineData("C:/x", "relative")]
    [InlineData("a//b", "empty segment")]
    [InlineData("./src", "'.' and '..'")]
    [InlineData("src/../x", "'.' and '..'")]
    [InlineData("", "empty")]
    [InlineData("caf\u00e9/**", "printable ASCII")]
    [InlineData("src/\u202Egnp.exe", "printable ASCII")]
    [InlineData("a\tb", "printable ASCII")]
    public void Unsupported_syntax_is_rejected_with_a_precise_message(string pattern, string expectedFragment)
    {
        Assert.False(PathPattern.TryCompile(pattern, out var compiled, out var error));
        Assert.Null(compiled);
        Assert.Contains(expectedFragment, error, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => PathPattern.Compile(pattern));
    }

    [Fact]
    public void Overlong_patterns_are_rejected() =>
        Assert.False(PathPattern.TryCompile(new string('a', PathPattern.MaxLength + 1), out _, out _));

    [Fact]
    public void Matching_is_identical_on_every_platform()
    {
        // BARC builds with InvariantGlobalization, so no OS or user culture can influence comparisons; the matcher
        // compares ordinal code units. Case variants (including Turkish dotted/dotless I) never match each other.
        Assert.True(AppContext.TryGetSwitch("System.Globalization.Invariant", out var invariant) && invariant);
        Assert.Throws<CultureNotFoundException>(() => CultureInfo.GetCultureInfo("tr-TR"));
        Assert.True(PathPattern.Compile("I/**").IsMatch(RepositoryPath.Create("I/x")));
        Assert.False(PathPattern.Compile("I/**").IsMatch(RepositoryPath.Create("i/x")));
        Assert.False(PathPattern.Compile("I/**").IsMatch(RepositoryPath.Create("\u0130/x")));
        Assert.False(PathPattern.Compile("i/**").IsMatch(RepositoryPath.Create("\u0131/x")));
    }

    [Fact]
    public void Pathological_patterns_match_in_linear_time()
    {
        // 4 KiB path of single-letter segments against alternating '**' segments that force maximal exploration.
        var path = RepositoryPath.Create(string.Join('/', Enumerable.Repeat("a", 2048)).Insert(0, "a")[..RepositoryPath.MaxLength].TrimEnd('/'));
        var pattern = PathPattern.Compile(string.Concat(Enumerable.Repeat("**/a*/", 60)) + "*b");
        Assert.False(pattern.IsMatch(path)); // warm-up and correctness

        var stopwatch = Stopwatch.StartNew();
        for (var i = 0; i < 10; i++)
        {
            Assert.False(pattern.IsMatch(path));
        }

        stopwatch.Stop();
        Assert.True(stopwatch.Elapsed.TotalMilliseconds / 10 < 10, $"Average match took {stopwatch.Elapsed.TotalMilliseconds / 10:F2} ms.");
    }

    [Fact]
    public void Long_wildcard_segments_do_not_backtrack_catastrophically()
    {
        var name = new string('a', 4000);
        var pattern = PathPattern.Compile("*a*a*a*a*a*a*a*a*a*a*b");
        var stopwatch = Stopwatch.StartNew();
        Assert.False(pattern.IsMatch(RepositoryPath.Create(name)));
        Assert.True(stopwatch.ElapsedMilliseconds < 100, $"Took {stopwatch.ElapsedMilliseconds} ms.");
    }

    [Theory]
    [InlineData("src/**", "src")]
    [InlineData("**/x", "x")]
    [InlineData("*/bin/*.dll", "x/bin/.dll")]
    [InlineData("file?.txt", "filex.txt")]
    [InlineData(".github/*", ".github/x")]
    public void Shortest_witness_is_a_matching_path(string pattern, string expected)
    {
        var compiled = PathPattern.Compile(pattern);
        var witness = compiled.ShortestWitness();
        Assert.NotNull(witness);
        Assert.Equal(expected, witness.Value);
        Assert.True(compiled.IsMatch(witness));
    }

    [Fact]
    public void Match_everything_has_no_witness() => Assert.Null(PathPattern.Compile("**").ShortestWitness());

    [Fact]
    public void The_path_matcher_uses_no_regular_expressions()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Barc.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        // The matcher's own files. FileSystemPaths deals with real host paths and is deliberately excluded.
        string[] matcherFiles = ["PathPattern.cs", "PathPatternSet.cs", "RepositoryPath.cs", "ProtectedPaths.cs"];
        foreach (var file in matcherFiles.Select(f => Path.Combine(directory.FullName, "src", "Barc.Core", "Paths", f)))
        {
            Assert.True(File.Exists(file), $"{file} is missing; update this test if the matcher was reorganized.");
            var source = File.ReadAllText(file);
            Assert.DoesNotContain("Regex", source, StringComparison.Ordinal);
            Assert.DoesNotContain("FileSystemName", source, StringComparison.Ordinal);
            Assert.DoesNotContain("GetFullPath", source, StringComparison.Ordinal);
        }
    }

    private static string Unescape(string text)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\\' && i + 5 < text.Length && text[i + 1] == 'u')
            {
                builder.Append((char)int.Parse(text.AsSpan(i + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                i += 5;
            }
            else if (text[i] == '\\' && i + 9 < text.Length && text[i + 1] == 'U')
            {
                builder.Append(char.ConvertFromUtf32(int.Parse(text.AsSpan(i + 2, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture)));
                i += 9;
            }
            else
            {
                builder.Append(text[i]);
            }
        }

        return builder.ToString();
    }
}

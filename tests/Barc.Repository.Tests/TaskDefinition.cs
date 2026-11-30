using System.Text.RegularExpressions;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Barc.Repository.Tests;

/// <summary>Front matter of a roadmap task file (docs/roadmap/tasks/BARC-NNN.md).</summary>
public sealed record TaskDefinition
{
    public required string Id { get; init; }

    public required string Title { get; init; }

    public required string Milestone { get; init; }

    public required string Priority { get; init; }

    public required string Status { get; init; }

    public required IReadOnlyList<string> Dependencies { get; init; }

    public required IReadOnlyList<string> OptionalDependencies { get; init; }

    public required string Complexity { get; init; }

    public required string Risk { get; init; }

    public string File => $"docs/roadmap/tasks/{Id}.md";

    public int MilestoneNumber => int.Parse(Milestone.AsSpan(1), System.Globalization.CultureInfo.InvariantCulture);
}

internal static partial class TaskFiles
{
    public static readonly string Directory = RepositoryFiles.Combine("docs", "roadmap", "tasks");

    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .Build();

    public static IReadOnlyList<(TaskDefinition Task, string Body)> Load() =>
        [.. System.IO.Directory.GetFiles(Directory, "BARC-*.md").Order(StringComparer.Ordinal).Select(Parse)];

    private static (TaskDefinition, string) Parse(string path)
    {
        var text = File.ReadAllText(path).ReplaceLineEndings("\n");
        var match = FrontMatter().Match(text);
        Assert.True(match.Success, $"{RepositoryFiles.Relative(path)} has no YAML front matter.");
        var raw = Deserializer.Deserialize<RawFrontMatter>(match.Groups[1].Value);
        var task = new TaskDefinition
        {
            Id = raw.Id ?? string.Empty,
            Title = raw.Title ?? string.Empty,
            Milestone = raw.Milestone ?? string.Empty,
            Priority = raw.Priority ?? string.Empty,
            Status = raw.Status ?? string.Empty,
            Dependencies = raw.Dependencies ?? [],
            OptionalDependencies = raw.OptionalDependencies ?? [],
            Complexity = raw.Complexity ?? string.Empty,
            Risk = raw.Risk ?? string.Empty,
        };
        return (task, text[match.Length..]);
    }

    [GeneratedRegex(@"\A---\n(.*?)\n---\n", RegexOptions.Singleline)]
    private static partial Regex FrontMatter();

#pragma warning disable CA1812, CA2227, CA1002 // Instantiated by YamlDotNet.
    private sealed class RawFrontMatter
    {
        public string? Id { get; set; }

        public string? Title { get; set; }

        public string? Milestone { get; set; }

        public string? Priority { get; set; }

        public string? Status { get; set; }

        public List<string>? Dependencies { get; set; }

        public List<string>? OptionalDependencies { get; set; }

        public string? Complexity { get; set; }

        public string? Risk { get; set; }
    }
#pragma warning restore CA1812, CA2227, CA1002
}

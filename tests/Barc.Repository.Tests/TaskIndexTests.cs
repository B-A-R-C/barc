using System.Text.Json;

namespace Barc.Repository.Tests;

/// <summary>
/// Keeps the roadmap honest: task files, the machine-readable index and the dependency graph must agree.
/// Set BARC_UPDATE_TASK_INDEX=1 to regenerate docs/roadmap/tasks.json from the task files.
/// </summary>
public sealed class TaskIndexTests
{
    private static readonly string[] RequiredSections =
    [
        "## Problem statement", "## Objective", "## Detailed implementation requirements", "## Relevant components",
        "## Proposed approach", "## Expected artifacts", "## Acceptance criteria", "## Required tests",
        "## Security considerations", "## Documentation updates", "## Dependencies", "## Definition of Done",
    ];

    private static readonly HashSet<string> Priorities = ["critical", "high", "medium", "low"];
    private static readonly HashSet<string> Statuses = ["planned", "in-progress", "blocked", "done"];
    private static readonly HashSet<string> Levels = ["small", "medium", "large"];
    private static readonly HashSet<string> Risks = ["low", "medium", "high"];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly Lazy<IReadOnlyList<(TaskDefinition Task, string Body)>> Tasks = new(TaskFiles.Load);

    private static Dictionary<string, TaskDefinition> ById => Tasks.Value.ToDictionary(t => t.Task.Id, t => t.Task);

    [Fact]
    public void Task_files_exist() => Assert.True(Tasks.Value.Count >= 100, $"Only {Tasks.Value.Count} task files found.");

    [Fact]
    public void Front_matter_fields_are_valid()
    {
        foreach (var (task, _) in Tasks.Value)
        {
            Assert.Matches("^BARC-[0-9]{3}$", task.Id);
            Assert.True(File.Exists(RepositoryFiles.Combine(task.File)), $"{task.Id}: file name must match id.");
            Assert.False(string.IsNullOrWhiteSpace(task.Title), $"{task.Id}: title");
            Assert.Matches("^M([0-9]|1[0-2])$", task.Milestone);
            Assert.Contains(task.Priority, Priorities);
            Assert.Contains(task.Status, Statuses);
            Assert.Contains(task.Complexity, Levels);
            Assert.Contains(task.Risk, Risks);
        }
    }

    [Fact]
    public void Task_files_contain_every_required_section_in_order()
    {
        foreach (var (task, body) in Tasks.Value)
        {
            Assert.Contains($"# {task.Id}: {task.Title}", body, StringComparison.Ordinal);
            Assert.DoesNotContain("<!-- BODY", body, StringComparison.Ordinal);
            Assert.DoesNotContain("<!-- DOD", body, StringComparison.Ordinal);
            var position = -1;
            foreach (var section in RequiredSections)
            {
                var next = body.IndexOf("\n" + section + "\n", StringComparison.Ordinal);
                Assert.True(next > position, $"{task.Id}: section '{section}' is missing or out of order.");
                position = next;
            }
        }
    }

    [Fact]
    public void Dependencies_reference_existing_tasks_and_blockers_never_point_to_later_milestones()
    {
        var byId = ById;
        foreach (var (task, _) in Tasks.Value)
        {
            foreach (var dependency in task.Dependencies.Concat(task.OptionalDependencies))
            {
                Assert.True(byId.ContainsKey(dependency), $"{task.Id} depends on unknown task {dependency}.");
                Assert.NotEqual(task.Id, dependency);
            }

            foreach (var blocker in task.Dependencies)
            {
                Assert.True(
                    byId[blocker].MilestoneNumber <= task.MilestoneNumber,
                    $"{task.Id} ({task.Milestone}) is blocked by {blocker} in a later milestone ({byId[blocker].Milestone}).");
            }

            Assert.Empty(task.Dependencies.Intersect(task.OptionalDependencies));
        }
    }

    [Fact]
    public void Dependency_graph_is_acyclic()
    {
        var byId = ById;
        var state = new Dictionary<string, int>();
        void Visit(string id, Stack<string> path)
        {
            if (state.GetValueOrDefault(id) == 2)
            {
                return;
            }

            Assert.True(state.GetValueOrDefault(id) != 1, "Dependency cycle: " + string.Join(" -> ", path.Reverse().Append(id)));
            state[id] = 1;
            path.Push(id);
            foreach (var next in byId[id].Dependencies.Concat(byId[id].OptionalDependencies))
            {
                Visit(next, path);
            }

            path.Pop();
            state[id] = 2;
        }

        foreach (var id in byId.Keys)
        {
            Visit(id, new Stack<string>());
        }
    }

    [Fact]
    public void Completed_tasks_have_completed_blockers()
    {
        var byId = ById;
        foreach (var (task, _) in Tasks.Value.Where(t => t.Task.Status == "done"))
        {
            foreach (var blocker in task.Dependencies)
            {
                Assert.True(byId[blocker].Status == "done", $"{task.Id} is done but its blocker {blocker} is {byId[blocker].Status}.");
            }
        }
    }

    [Fact]
    public void Task_index_matches_task_files()
    {
        var expected = BuildIndex();
        var path = RepositoryFiles.Combine("docs", "roadmap", "tasks.json");
        var serialized = JsonSerializer.Serialize(expected, JsonOptions).ReplaceLineEndings("\n") + "\n";

        if (Environment.GetEnvironmentVariable("BARC_UPDATE_TASK_INDEX") == "1")
        {
            File.WriteAllText(path, serialized);
        }

        Assert.True(File.Exists(path), "docs/roadmap/tasks.json is missing. Run the tests with BARC_UPDATE_TASK_INDEX=1.");
        Assert.True(
            string.Equals(serialized, File.ReadAllText(path).ReplaceLineEndings("\n"), StringComparison.Ordinal),
            "docs/roadmap/tasks.json is out of date. Run the tests with BARC_UPDATE_TASK_INDEX=1 and commit the result.");
    }

    [Fact]
    public void Roadmap_lists_every_task_with_its_current_status()
    {
        var roadmap = File.ReadAllText(RepositoryFiles.Combine("docs", "roadmap", "roadmap.md"));
        foreach (var (task, _) in Tasks.Value)
        {
            var row = roadmap.Split('\n').FirstOrDefault(line => line.StartsWith($"| [{task.Id}]", StringComparison.Ordinal));
            Assert.True(row is not null, $"{task.Id} is missing from docs/roadmap/roadmap.md.");
            Assert.Contains($"| {task.Status} |", row, StringComparison.Ordinal);
        }
    }

    private static TaskIndex BuildIndex()
    {
        var tasks = Tasks.Value.Select(t => t.Task).OrderBy(t => t.Id, StringComparer.Ordinal).ToList();
        var milestones = tasks
            .GroupBy(t => t.Milestone)
            .OrderBy(g => g.First().MilestoneNumber)
            .Select(g => new MilestoneEntry(g.Key, [.. g.Select(t => t.Id)]))
            .ToList();
        return new TaskIndex(
            1,
            "Generated from docs/roadmap/tasks/*.md by tests/Barc.Repository.Tests. Do not edit by hand.",
            milestones,
            [.. tasks.Select(t => new TaskEntry(t.Id, t.Title, t.Milestone, t.Priority, t.Status, t.Dependencies, t.OptionalDependencies, t.Complexity, t.Risk, t.File))]);
    }

    private sealed record TaskIndex(int SchemaVersion, string Comment, IReadOnlyList<MilestoneEntry> Milestones, IReadOnlyList<TaskEntry> Tasks);

    private sealed record MilestoneEntry(string Id, IReadOnlyList<string> Tasks);

    private sealed record TaskEntry(
        string Id,
        string Title,
        string Milestone,
        string Priority,
        string Status,
        IReadOnlyList<string> Dependencies,
        IReadOnlyList<string> OptionalDependencies,
        string Complexity,
        string Risk,
        string File);
}

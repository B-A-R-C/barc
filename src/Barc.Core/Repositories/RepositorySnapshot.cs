using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using Barc.Core.Findings;
using Barc.Core.Paths;

namespace Barc.Core.Repositories;

/// <summary>A git commit id: 40 (SHA-1) or 64 (SHA-256) hexadecimal characters, normalized to lowercase.</summary>
/// <remarks>Validated so that a commit id can never carry anything else (options, shell syntax) into a git invocation.</remarks>
public readonly record struct CommitId
{
    private CommitId(string value) => Value = value;

    /// <summary>Gets the lowercase hexadecimal id.</summary>
    public string Value { get; }

    /// <summary>Parses a commit id.</summary>
    /// <param name="text">The candidate.</param>
    /// <param name="commit">The parsed id.</param>
    public static bool TryParse(string? text, out CommitId commit)
    {
        commit = default;
        if (text is not { Length: 40 or 64 } || !text.All(char.IsAsciiHexDigit))
        {
            return false;
        }

        commit = new CommitId(text.ToLowerInvariant());
        return true;
    }

    /// <summary>Parses a commit id.</summary>
    /// <param name="text">The text.</param>
    /// <exception cref="FormatException">The text is not 40 or 64 hexadecimal characters.</exception>
    public static CommitId Parse(string text) =>
        TryParse(text, out var commit) ? commit : throw new FormatException($"'{text}' is not a commit id (40 or 64 hexadecimal characters).");

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;
}

/// <summary>The identity of a repository snapshot: <c>snap1:</c> followed by 64 lowercase hexadecimal characters.</summary>
public readonly record struct SnapshotId
{
    private const string Prefix = "snap1:";

    private SnapshotId(string value) => Value = value;

    /// <summary>Gets the canonical text.</summary>
    public string Value { get; }

    /// <summary>Parses a snapshot id.</summary>
    /// <param name="text">The candidate.</param>
    /// <param name="id">The parsed id.</param>
    public static bool TryParse([NotNullWhen(true)] string? text, out SnapshotId id)
    {
        id = default;
        if (text is null || text.Length != Prefix.Length + 64 || !text.StartsWith(Prefix, StringComparison.Ordinal)
            || text.AsSpan(Prefix.Length).ContainsAnyExcept(LowerHex.Digits))
        {
            return false;
        }

        id = new SnapshotId(text);
        return true;
    }

    /// <summary>Parses a snapshot id.</summary>
    /// <param name="text">The text.</param>
    /// <exception cref="FormatException">The text is not a snapshot id.</exception>
    public static SnapshotId Parse(string text) =>
        TryParse(text, out var id) ? id : throw new FormatException($"'{text}' is not a snapshot id (snap1:<64 hex>).");

    internal static SnapshotId FromHash(byte[] hash) => new(Prefix + Convert.ToHexStringLower(hash));

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;
}

/// <summary>
/// The repository state that findings, plans and authorizations refer to: which repository, branch and commit, under
/// which configuration and central policy. Two snapshots with the same identity fields have the same
/// <see cref="Id"/>, whenever they were captured.
/// </summary>
public sealed record RepositorySnapshot
{
    /// <summary>Initializes a snapshot after validating every field.</summary>
    /// <param name="repository">The repository identity (<c>owner/name</c>), established by the controller.</param>
    /// <param name="branch">The branch the commit was taken from.</param>
    /// <param name="commit">The commit.</param>
    /// <param name="configurationHash">Hash of <c>.barc/config.yaml</c> and <c>.barc/tasks/**</c> at the commit (<see cref="ConfigurationHash"/>).</param>
    /// <param name="policyHash">The central policy content hash.</param>
    /// <param name="capturedAt">When the snapshot was taken (not part of the identity).</param>
    public RepositorySnapshot(RepositoryPath repository, string branch, CommitId commit, string configurationHash, string policyHash, DateTimeOffset capturedAt)
    {
        ArgumentNullException.ThrowIfNull(repository);
        if (!IsValidBranch(branch))
        {
            throw new ArgumentException($"'{branch}' is not a valid branch name.", nameof(branch));
        }

        if (commit.Value is null)
        {
            throw new ArgumentException("A commit is required.", nameof(commit));
        }

        Repository = repository;
        Branch = branch;
        Commit = commit;
        ConfigurationHash = RequireHash(configurationHash, nameof(configurationHash));
        PolicyHash = RequireHash(policyHash, nameof(policyHash));
        CapturedAt = capturedAt;
        Id = ComputeId();
    }

    /// <summary>Gets the repository identity.</summary>
    public RepositoryPath Repository { get; }

    /// <summary>Gets the branch.</summary>
    public string Branch { get; }

    /// <summary>Gets the commit.</summary>
    public CommitId Commit { get; }

    /// <summary>Gets the configuration hash.</summary>
    public string ConfigurationHash { get; }

    /// <summary>Gets the central policy hash.</summary>
    public string PolicyHash { get; }

    /// <summary>Gets when the snapshot was captured.</summary>
    public DateTimeOffset CapturedAt { get; }

    /// <summary>
    /// Gets the identity: <c>snap1:</c> + SHA-256 over the canonical JSON
    /// <c>{"v":1,"repository":…,"branch":…,"commit":…,"configuration":…,"policy":…}</c> (escaping as in fingerprint v1).
    /// <see cref="CapturedAt"/> is deliberately excluded.
    /// </summary>
    public SnapshotId Id { get; }

    /// <summary>Returns <see langword="true"/> if <paramref name="branch"/> is an acceptable branch name.</summary>
    /// <param name="branch">The candidate.</param>
    /// <remarks>A conservative subset of git's ref-name rules: no whitespace, control characters, <c>..</c>,
    /// <c>~ ^ : ? * [ \</c>, leading or trailing <c>/</c>, leading <c>-</c>, or trailing <c>.lock</c>.</remarks>
    public static bool IsValidBranch(string? branch) =>
        branch is { Length: > 0 and <= 255 }
        && !branch.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c is '~' or '^' or ':' or '?' or '*' or '[' or '\\')
        && !branch.Contains("..", StringComparison.Ordinal)
        && !branch.Contains("//", StringComparison.Ordinal)
        && !branch.Contains("@{", StringComparison.Ordinal)
        && branch[0] is not ('/' or '-' or '.')
        && branch[^1] is not ('/' or '.')
        && !branch.EndsWith(".lock", StringComparison.Ordinal);

    private SnapshotId ComputeId()
    {
        var builder = new StringBuilder("{\"v\":1,\"repository\":");
        FindingFingerprinter.AppendString(builder, Repository.Value);
        builder.Append(",\"branch\":");
        FindingFingerprinter.AppendString(builder, Branch);
        builder.Append(",\"commit\":");
        FindingFingerprinter.AppendString(builder, Commit.Value);
        builder.Append(",\"configuration\":");
        FindingFingerprinter.AppendString(builder, ConfigurationHash);
        builder.Append(",\"policy\":");
        FindingFingerprinter.AppendString(builder, PolicyHash);
        builder.Append('}');
        return SnapshotId.FromHash(SHA256.HashData(FindingFingerprinter.Encode(builder.ToString())));
    }

    private static string RequireHash(string hash, string name) =>
        hash is { Length: 71 } && hash.StartsWith("sha256:", StringComparison.Ordinal) && !hash.AsSpan(7).ContainsAnyExcept(LowerHex.Digits)
            ? hash
            : throw new ArgumentException("Expected 'sha256:' followed by 64 lowercase hexadecimal characters.", name);
}

internal static class LowerHex
{
    internal static readonly System.Buffers.SearchValues<char> Digits = System.Buffers.SearchValues.Create("0123456789abcdef");
}

/// <summary>Computes the configuration hash of a snapshot.</summary>
public static class ConfigurationHash
{
    private static readonly PathPatternSet Covered = PathPatternSet.Compile([".barc/config.yaml", ".barc/tasks/**"]);

    /// <summary>
    /// Hashes the configuration files at a commit: <c>sha256:</c> over the lines <c>&lt;path&gt;\0&lt;sha256 of bytes&gt;\n</c>,
    /// ordered by path (ordinal). Only <c>.barc/config.yaml</c> and <c>.barc/tasks/**</c> are accepted, so nothing can be
    /// silently left out of or added to the hash. No files gives a well-defined hash too.
    /// </summary>
    /// <param name="files">The configuration files and their exact bytes.</param>
    /// <exception cref="ArgumentException">A path is outside the configuration files or listed twice.</exception>
    public static string Compute(IEnumerable<(RepositoryPath Path, ReadOnlyMemory<byte> Content)> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var list = files.ToList();
        if (list.FirstOrDefault(f => f.Path is null || !Covered.IsMatch(f.Path)) is { Path: { } outside })
        {
            throw new ArgumentException($"'{outside}' is not a configuration file (.barc/config.yaml or .barc/tasks/**).", nameof(files));
        }

        if (list.Select(f => f.Path.Value).Distinct(StringComparer.Ordinal).Count() != list.Count)
        {
            throw new ArgumentException("A configuration file is listed more than once.", nameof(files));
        }

        var builder = new StringBuilder();
        foreach (var (path, content) in list.OrderBy(f => f.Path.Value, StringComparer.Ordinal))
        {
            builder.Append(path.Value).Append('\0').Append(Convert.ToHexStringLower(SHA256.HashData(content.Span))).Append('\n');
        }

        return "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }
}

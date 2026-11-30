using Barc.Core.Findings;

namespace Barc.Core.Tasks;

/// <summary>Why a task exists: one or more findings, or an explicit task definition (<c>.barc/tasks/</c>).</summary>
public sealed record TaskOrigin
{
    private TaskOrigin(IReadOnlyList<FindingFingerprint> fingerprints, string? definitionId)
    {
        Fingerprints = fingerprints;
        DefinitionId = definitionId;
    }

    /// <summary>Gets the source finding fingerprints (sorted, distinct); empty for explicit task definitions.</summary>
    public IReadOnlyList<FindingFingerprint> Fingerprints { get; }

    /// <summary>Gets the explicit task definition id, or <see langword="null"/> for finding-based tasks.</summary>
    public string? DefinitionId { get; }

    /// <summary>Creates an origin from findings.</summary>
    /// <param name="fingerprints">At least one fingerprint.</param>
    public static TaskOrigin FromFindings(IEnumerable<FindingFingerprint> fingerprints)
    {
        ArgumentNullException.ThrowIfNull(fingerprints);
        var list = fingerprints.Distinct().OrderBy(f => f.Value, StringComparer.Ordinal).ToList();
        if (list.Count == 0 || list.Exists(f => f.Value is null))
        {
            throw new ArgumentException("A finding-based task needs at least one valid fingerprint.", nameof(fingerprints));
        }

        return new TaskOrigin(list, null);
    }

    /// <summary>Creates an origin from an explicit task definition.</summary>
    /// <param name="definitionId">The kebab-case task definition id.</param>
    public static TaskOrigin FromDefinition(string definitionId)
    {
        if (!FindingCategory.IsValid(definitionId))
        {
            throw new ArgumentException($"'{definitionId}' is not a valid task definition id (lowercase kebab-case).", nameof(definitionId));
        }

        return new TaskOrigin([], definitionId);
    }

    /// <inheritdoc />
    public bool Equals(TaskOrigin? other) =>
        other is not null && DefinitionId == other.DefinitionId && Fingerprints.SequenceEqual(other.Fingerprints);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(DefinitionId, Fingerprints.Count, Fingerprints.Count > 0 ? Fingerprints[0] : default);
}

using Barc.Core.Paths;

namespace Barc.Core.Findings;

/// <summary>
/// The components that identify a finding across runs (fingerprint algorithm v1). Line numbers are deliberately
/// absent: a finding that moves within its file or symbol keeps its identity.
/// </summary>
/// <remarks>Specification: docs/architecture/discovery-and-planning.md, "Fingerprint algorithm v1".</remarks>
public sealed record FingerprintInput
{
    /// <summary>Maximum length of <see cref="ProducerId"/>.</summary>
    public const int MaxProducerIdLength = 256;

    /// <summary>Maximum length of <see cref="Symbol"/> and <see cref="EvidenceKey"/>.</summary>
    public const int MaxKeyLength = 1024;

    /// <summary>Initializes a new input after validating every component.</summary>
    /// <param name="producerId">Analyzer and rule identity, e.g. <c>barc.markers/todo</c>, <c>sarif:CodeQL/js/sql-injection</c> or <c>ai-discovery</c>.</param>
    /// <param name="category">The finding category.</param>
    /// <param name="path">The primary location's repository path.</param>
    /// <param name="symbol">Optional symbol (type, member, function); surrounding ASCII whitespace is trimmed and empty means none.</param>
    /// <param name="evidenceKey">A stable, producer-defined key, usually created with <see cref="EvidenceKeys"/>.</param>
    /// <exception cref="ArgumentException">A component is missing, too long or contains control characters.</exception>
    public FingerprintInput(string producerId, FindingCategory category, RepositoryPath path, string? symbol, string evidenceKey)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (category.Value is null)
        {
            throw new ArgumentException("A category is required.", nameof(category));
        }

        ProducerId = Check(producerId, MaxProducerIdLength, nameof(producerId));
        Category = category;
        Path = path;
        var trimmed = symbol?.Trim(' ', '\t', '\n', '\r', '\f', '\v');
        Symbol = string.IsNullOrEmpty(trimmed) ? null : Check(trimmed, MaxKeyLength, nameof(symbol));
        EvidenceKey = Check(evidenceKey, MaxKeyLength, nameof(evidenceKey));
    }

    /// <summary>Gets the producer identity.</summary>
    public string ProducerId { get; }

    /// <summary>Gets the category.</summary>
    public FindingCategory Category { get; }

    /// <summary>Gets the primary location's path.</summary>
    public RepositoryPath Path { get; }

    /// <summary>Gets the optional symbol.</summary>
    public string? Symbol { get; }

    /// <summary>Gets the evidence key.</summary>
    public string EvidenceKey { get; }

    private static string Check(string? value, int maxLength, string name)
    {
        if (string.IsNullOrEmpty(value) || value.All(c => c is ' ' or '\t' or '\n' or '\r' or '\f' or '\v'))
        {
            throw new ArgumentException("The value is required.", name);
        }

        if (value.Length > maxLength)
        {
            throw new ArgumentException($"The value exceeds {maxLength} characters.", name);
        }

        if (value.Any(char.IsControl))
        {
            throw new ArgumentException("The value contains control characters.", name);
        }

        return value;
    }
}

using System.Text.RegularExpressions;

namespace Barc.Core.Findings;

/// <summary>
/// An extensible, kebab-case category of a finding (for example <c>duplication</c> or <c>security</c>).
/// </summary>
/// <remarks>
/// Categories are strings rather than an enum so that analyzer extensions can contribute new categories
/// without changing the core. Well-known categories are exposed as static members.
/// </remarks>
public readonly partial record struct FindingCategory
{
    /// <summary>Initializes a new category after validating its format.</summary>
    /// <param name="value">A kebab-case identifier of 1 to 64 characters.</param>
    public FindingCategory(string value)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException($"'{value}' is not a valid finding category. Use lowercase kebab-case, at most 64 characters.", nameof(value));
        }

        Value = value;
    }

    /// <summary>Gets the category identifier.</summary>
    public string Value { get; }

    /// <summary>Technical debt, e.g. workarounds and deferred clean-up.</summary>
    public static FindingCategory TechnicalDebt { get; } = new("technical-debt");

    /// <summary>Duplicated code or logic.</summary>
    public static FindingCategory Duplication { get; } = new("duplication");

    /// <summary>Missing, redundant or weak tests.</summary>
    public static FindingCategory Testing { get; } = new("testing");

    /// <summary>Potential correctness defects.</summary>
    public static FindingCategory Correctness { get; } = new("correctness");

    /// <summary>Performance bottlenecks and unnecessary allocations.</summary>
    public static FindingCategory Performance { get; } = new("performance");

    /// <summary>Architectural inconsistencies.</summary>
    public static FindingCategory Architecture { get; } = new("architecture");

    /// <summary>Maintainability problems.</summary>
    public static FindingCategory Maintainability { get; } = new("maintainability");

    /// <summary>Documentation gaps or errors.</summary>
    public static FindingCategory Documentation { get; } = new("documentation");

    /// <summary>Potential security vulnerabilities.</summary>
    public static FindingCategory Security { get; } = new("security");

    /// <summary>Obsolete implementations or dependencies.</summary>
    public static FindingCategory Obsolescence { get; } = new("obsolescence");

    /// <summary>Opportunities to simplify code.</summary>
    public static FindingCategory Simplification { get; } = new("simplification");

    /// <summary>Dependency updates and advisories.</summary>
    public static FindingCategory Dependencies { get; } = new("dependencies");

    /// <summary>Gets all well-known categories.</summary>
    public static IReadOnlyList<FindingCategory> WellKnown { get; } =
    [
        TechnicalDebt, Duplication, Testing, Correctness, Performance, Architecture,
        Maintainability, Documentation, Security, Obsolescence, Simplification, Dependencies,
    ];

    /// <summary>Returns <see langword="true"/> if <paramref name="value"/> is a syntactically valid category.</summary>
    /// <param name="value">The candidate value.</param>
    public static bool IsValid(string? value) => value is { Length: > 0 and <= 64 } && KebabCase().IsMatch(value);

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex KebabCase();
}

namespace Barc.Configuration.Diagnostics;

/// <summary>
/// Stable configuration diagnostic codes. Codes are part of the public contract (they appear in
/// machine-readable output) and must never be reused for a different meaning.
/// </summary>
/// <remarks>
/// <c>CFG00xx</c>: source and syntax level. <c>CFG01xx</c>: semantic validation. <c>CFG02xx</c>: notices
/// about capabilities that the running BARC version does not implement yet.
/// The full table is documented in docs/operations/configuration-reference.md.
/// </remarks>
public static class DiagnosticCodes
{
    /// <summary>The configuration file does not exist or cannot be read.</summary>
    public const string SourceUnreadable = "CFG0001";

    /// <summary>The configuration file exceeds the maximum permitted size.</summary>
    public const string SourceTooLarge = "CFG0002";

    /// <summary>The configuration is not well-formed YAML.</summary>
    public const string YamlSyntax = "CFG0003";

    /// <summary>YAML anchors, aliases or merge keys are used. They are rejected to prevent expansion attacks and hidden values.</summary>
    public const string AnchorsNotPermitted = "CFG0004";

    /// <summary>An explicit YAML tag is used. Tags are rejected to prevent type confusion.</summary>
    public const string TagsNotPermitted = "CFG0005";

    /// <summary>The document is nested deeper than permitted.</summary>
    public const string NestingTooDeep = "CFG0006";

    /// <summary>A key is not part of the schema or a value has the wrong type.</summary>
    public const string SchemaMismatch = "CFG0007";

    /// <summary>The <c>schema_version</c> key is missing.</summary>
    public const string SchemaVersionMissing = "CFG0008";

    /// <summary>The <c>schema_version</c> is not supported by this BARC version.</summary>
    public const string SchemaVersionUnsupported = "CFG0009";

    /// <summary>A value looks like a credential. Secrets must never be stored in repository configuration.</summary>
    public const string PossibleSecret = "CFG0010";

    /// <summary>A mapping contains the same key more than once.</summary>
    public const string DuplicateKey = "CFG0011";

    /// <summary>The source contains more than one YAML document, or the root is not a mapping.</summary>
    public const string InvalidDocumentStructure = "CFG0012";

    /// <summary>A required value is missing.</summary>
    public const string RequiredValueMissing = "CFG0100";

    /// <summary>A value is not one of the permitted identifiers.</summary>
    public const string InvalidEnumValue = "CFG0101";

    /// <summary>A duration is not in the form <c>&lt;integer&gt;(s|m|h|d)</c>.</summary>
    public const string InvalidDuration = "CFG0102";

    /// <summary>A number is outside its permitted range.</summary>
    public const string OutOfRange = "CFG0103";

    /// <summary>Budget limits are inconsistent, e.g. a per-task limit larger than the per-run limit.</summary>
    public const string InconsistentBudget = "CFG0104";

    /// <summary>A currency is not a three-letter ISO 4217 code.</summary>
    public const string InvalidCurrency = "CFG0105";

    /// <summary>A path pattern is malformed, absolute or escapes the repository.</summary>
    public const string InvalidPathPattern = "CFG0106";

    /// <summary>A protected path (e.g. <c>.barc/**</c>, <c>.github/**</c>) is listed as writable.</summary>
    public const string ProtectedPath = "CFG0107";

    /// <summary>A command definition is invalid.</summary>
    public const string InvalidCommand = "CFG0108";

    /// <summary>A reference points to an undefined item (command, provider).</summary>
    public const string UnknownReference = "CFG0109";

    /// <summary>An identifier is not lowercase kebab-case.</summary>
    public const string InvalidIdentifier = "CFG0110";

    /// <summary>An identifier is defined more than once.</summary>
    public const string DuplicateIdentifier = "CFG0111";

    /// <summary>Capabilities are enabled without the capabilities or settings they depend on.</summary>
    public const string CapabilityDependency = "CFG0112";

    /// <summary>A setting would exceed a limit that repository configuration is never allowed to exceed.</summary>
    public const string PolicyCeiling = "CFG0113";

    /// <summary>A capability is enabled that this BARC version does not implement; it has no effect.</summary>
    public const string NotImplemented = "CFG0200";
}

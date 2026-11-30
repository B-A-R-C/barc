namespace Barc.Configuration.Diagnostics;

/// <summary>
/// Stable configuration diagnostic codes. Codes are part of the public contract (they appear in
/// machine-readable output) and must never be reused for a different meaning.
/// </summary>
/// <remarks>
/// <c>CFG00xx</c>: source and syntax level, shared by every BARC YAML file. <c>CFG01xx</c>: semantic validation of
/// repository configuration. <c>CFG02xx</c>: notices about capabilities the running BARC version does not implement
/// yet. <c>POL0xxx</c>: central operator policy. <c>PRC0xxx</c>: price tables.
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

    /// <summary>The policy file lies inside the analyzed repository; repositories must never supply their own central policy.</summary>
    public const string PolicyInsideRepository = "POL0001";

    /// <summary>The policy's <c>schema_version</c> is missing or unsupported.</summary>
    public const string PolicySchemaVersion = "POL0100";

    /// <summary>A required policy value is missing.</summary>
    public const string PolicyRequiredValueMissing = "POL0101";

    /// <summary>A policy value is not one of the permitted identifiers (including unknown model tiers).</summary>
    public const string PolicyInvalidEnumValue = "POL0102";

    /// <summary>A policy identifier (organization, provider, model) is malformed.</summary>
    public const string PolicyInvalidIdentifier = "POL0103";

    /// <summary>A policy identifier is defined more than once.</summary>
    public const string PolicyDuplicateIdentifier = "POL0104";

    /// <summary>A credential reference is not a valid environment variable name.</summary>
    public const string PolicyInvalidCredentialReference = "POL0105";

    /// <summary>A network host is not an exact, lowercase DNS name.</summary>
    public const string PolicyInvalidHost = "POL0106";

    /// <summary>A per-repository override would widen the organization policy instead of narrowing it.</summary>
    public const string PolicyOverrideWidens = "POL0107";

    /// <summary>A budget value is negative or limits are inconsistent.</summary>
    public const string PolicyInvalidBudget = "POL0108";

    /// <summary>A repository match pattern is invalid.</summary>
    public const string PolicyInvalidPattern = "POL0109";

    /// <summary>Automatic authorization above the built-in ceiling (<c>medium</c>) was requested.</summary>
    public const string PolicyAutonomyCeiling = "POL0110";

    /// <summary>A file reference (e.g. <c>price_table</c>) is invalid.</summary>
    public const string PolicyInvalidPath = "POL0111";

    /// <summary>A provider, repository or override limit exceeds the organization-wide total for the same period.</summary>
    public const string PolicyBudgetExceedsOrganization = "POL0112";

    /// <summary>The repository requested a provider the central policy does not allow; it is not usable.</summary>
    public const string ProviderNarrowed = "POL1001";

    /// <summary>The repository describes a provider differently (kind or billing) than the central policy; it is not usable.</summary>
    public const string ProviderMismatch = "POL1002";

    /// <summary>The repository named a model the central policy does not allow; the explicit model is ignored.</summary>
    public const string ModelNarrowed = "POL1003";

    /// <summary>The repository enabled a capability (execution, pull requests) the central policy does not allow.</summary>
    public const string CapabilityNarrowed = "POL1004";

    /// <summary>The repository's automatic authorization level was lowered by central policy or a built-in ceiling.</summary>
    public const string AutonomyNarrowed = "POL1005";

    /// <summary>A repository budget limit was lowered by central policy.</summary>
    public const string BudgetNarrowed = "POL1006";

    /// <summary>A command requested network access but the central policy allows no hosts.</summary>
    public const string NetworkNarrowed = "POL1007";

    /// <summary>Repository and central budgets use different currencies; currencies are never converted.</summary>
    public const string CurrencyMismatch = "POL1100";

    /// <summary>The price table lies inside the analyzed repository; prices are operator-only input.</summary>
    public const string PriceTableInsideRepository = "PRC0001";

    /// <summary>The price table's <c>schema_version</c> is missing or unsupported.</summary>
    public const string PriceSchemaVersion = "PRC0100";

    /// <summary>A required price table value is missing.</summary>
    public const string PriceRequiredValueMissing = "PRC0101";

    /// <summary>A value is not one of the permitted identifiers.</summary>
    public const string PriceInvalidEnumValue = "PRC0102";

    /// <summary>The table version, a provider id or a model id is malformed.</summary>
    public const string PriceInvalidIdentifier = "PRC0103";

    /// <summary>A price is negative.</summary>
    public const string PriceNegative = "PRC0104";

    /// <summary>A timestamp is malformed or lacks an explicit UTC offset, or an interval is empty or inverted.</summary>
    public const string PriceInvalidInterval = "PRC0105";

    /// <summary>Two prices for the same provider, model and billing model have overlapping effective intervals.</summary>
    public const string PriceOverlap = "PRC0106";

    /// <summary>The currency is not a three-letter ISO 4217 code.</summary>
    public const string PriceInvalidCurrency = "PRC0107";
}

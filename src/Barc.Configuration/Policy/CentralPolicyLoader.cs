using Barc.Configuration.Diagnostics;
using Barc.Configuration.Yaml;
using Barc.Core.Paths;

namespace Barc.Configuration.Policy;

/// <summary>The outcome of loading the central policy.</summary>
/// <param name="Policy">The policy, or <see langword="null"/> if any error was reported.</param>
/// <param name="Diagnostics">All diagnostics.</param>
public sealed record PolicyLoadResult(CentralPolicy? Policy, IReadOnlyList<ConfigurationDiagnostic> Diagnostics)
{
    /// <summary>Gets a value indicating whether the policy is valid.</summary>
    public bool IsValid => Policy is not null && !Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
}

/// <summary>
/// Resolves and loads the central (operator) policy. The policy comes only from an explicit source — the global
/// <c>--policy</c> option, then the <c>BARC_POLICY_FILE</c> environment variable — and never from a search of the
/// working directory or repository. Without either, the built-in conservative policy applies.
/// </summary>
public static class CentralPolicyLoader
{
    /// <summary>The environment variable naming the policy file.</summary>
    public const string EnvironmentVariable = "BARC_POLICY_FILE";

    /// <summary>The conventional policy file name (convention only; it is never searched for).</summary>
    public const string ConventionalFileName = "barc-policy.yaml";

    private const string Label = "Policy";

    /// <summary>Chooses the policy source: <paramref name="commandLinePath"/>, else <paramref name="environmentPath"/>, else built-in.</summary>
    /// <param name="commandLinePath">The <c>--policy</c> value, if any.</param>
    /// <param name="environmentPath">The <c>BARC_POLICY_FILE</c> value, if any.</param>
    /// <param name="workingDirectory">The directory relative paths are resolved against.</param>
    public static PolicySource ResolveSource(string? commandLinePath, string? environmentPath, string workingDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        if (!string.IsNullOrWhiteSpace(commandLinePath))
        {
            return new PolicySource(PolicySourceKind.CommandLine, Path.GetFullPath(commandLinePath, workingDirectory));
        }

        return !string.IsNullOrWhiteSpace(environmentPath)
            ? new PolicySource(PolicySourceKind.Environment, Path.GetFullPath(environmentPath, workingDirectory))
            : PolicySource.BuiltIn;
    }

    /// <summary>Loads the policy from <paramref name="source"/>.</summary>
    /// <param name="source">The resolved source.</param>
    /// <param name="repositoryRoot">The analyzed repository, if any; a policy file inside it is rejected.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    public static async Task<PolicyLoadResult> LoadAsync(PolicySource source, string? repositoryRoot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Kind == PolicySourceKind.BuiltIn)
        {
            return new PolicyLoadResult(CentralPolicy.BuiltIn, []);
        }

        var path = source.Path!;
        if (repositoryRoot is not null && FileSystemPaths.IsInside(path, repositoryRoot))
        {
            return new PolicyLoadResult(null, [StrictYaml.Error(
                DiagnosticCodes.PolicyInsideRepository,
                $"The policy file '{path}' is inside the analyzed repository '{repositoryRoot}'. Central policy must come from the operator, never from repository content.")]);
        }

        var (text, error) = await StrictYaml.ReadFileAsync(path, Label, cancellationToken).ConfigureAwait(false);
        return error is not null ? new PolicyLoadResult(null, [error]) : LoadText(text!, source, Path.GetDirectoryName(path));
    }

    /// <summary>Loads a policy from YAML text.</summary>
    /// <param name="text">The YAML text.</param>
    /// <param name="source">The source to record in the policy.</param>
    /// <param name="baseDirectory">Directory that relative file references (e.g. <c>price_table</c>) are resolved against.</param>
    public static PolicyLoadResult LoadText(string text, PolicySource source, string? baseDirectory)
    {
        var parsed = StrictYaml.Parse<RawPolicy>(text, Label);
        if (parsed.Raw is null)
        {
            return new PolicyLoadResult(null, parsed.Diagnostics);
        }

        var bag = new DiagnosticBag(parsed.Locations);
        var policy = new PolicyValidator(bag, baseDirectory).Validate(parsed.Raw, source);
        return new PolicyLoadResult(policy, bag.Items);
    }
}

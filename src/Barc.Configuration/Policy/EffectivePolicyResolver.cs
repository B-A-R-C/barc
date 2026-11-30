using Barc.Configuration.Diagnostics;
using Barc.Configuration.Model;
using Barc.Core.Budget;
using Barc.Core.Domain;
using Barc.Core.Paths;
using Barc.Core.Text;

namespace Barc.Configuration.Policy;

/// <summary>The outcome of resolving an effective policy.</summary>
/// <param name="Policy">The effective policy, or <see langword="null"/> if an error prevents a safe result.</param>
/// <param name="Diagnostics">Warnings about narrowed requests and errors that prevent a result.</param>
public sealed record EffectivePolicyResult(EffectivePolicy? Policy, IReadOnlyList<ConfigurationDiagnostic> Diagnostics)
{
    /// <summary>Gets a value indicating whether an effective policy was produced.</summary>
    public bool IsValid => Policy is not null && !Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
}

/// <summary>
/// Computes the effective policy = built-in invariants ∩ central policy ∩ repository configuration (ADR-0006).
/// Pure and deterministic: it takes only in-memory models and performs no I/O.
/// </summary>
/// <remarks>
/// <para>Combination rules (normative; docs/architecture/configuration.md):</para>
/// <list type="bullet">
/// <item>Numeric limits: minimum of the layers that set a value; money limits unset in every layer are zero.</item>
/// <item>Boolean permissions: logical AND. Allowlists: intersection.</item>
/// <item>Write permission: protected &gt; forbidden &gt; allowed (repository patterns, built-in protected paths).</item>
/// <item>Required approvals: maximum. Automatic authorization: minimum of repository, central and the built-in ceiling.</item>
/// <item>Risk rules: union (rules can only raise risk).</item>
/// <item>Central per-repository overrides that match the repository identity apply as an extra narrowing layer.</item>
/// <item>Provider and organization totals (shared across repositories) come from central policy only and are copied
/// with their provenance; unset means no shared limit.</item>
/// <item>On ties, provenance names the most authoritative layer (built-in, central, override, repository).</item>
/// </list>
/// <para>Requests the central policy forbids are narrowed with a <c>POL1xxx</c> warning; a currency mismatch is an error.</para>
/// </remarks>
public static class EffectivePolicyResolver
{
    /// <summary>Resolves the effective policy.</summary>
    /// <param name="invariants">The built-in invariants.</param>
    /// <param name="central">The central policy.</param>
    /// <param name="repository">The repository configuration.</param>
    /// <param name="identity">The repository identity (<c>owner/name</c>) as established by the controller, never taken from repository content.</param>
    public static EffectivePolicyResult Resolve(BuiltInInvariants invariants, CentralPolicy central, BarcConfiguration repository, RepositoryPath identity)
    {
        ArgumentNullException.ThrowIfNull(invariants);
        ArgumentNullException.ThrowIfNull(central);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(identity);

        var diagnostics = new List<ConfigurationDiagnostic>();
        var overrides = central.Repositories.Select((o, i) => (Override: o, Index: i)).Where(o => o.Override.Match.IsMatch(identity)).ToList();

        // ---- capabilities ------------------------------------------------------------------------------------
        var execution = And(
            [
                (PolicyLayer.Central, "autonomy.allow_execution", central.Autonomy.AllowExecution),
                .. overrides.Where(o => o.Override.Autonomy?.AllowExecution is not null)
                    .Select(o => (PolicyLayer.CentralRepositoryOverride, $"repositories[{o.Index}].autonomy.allow_execution", o.Override.Autonomy!.AllowExecution!.Value)),
                (PolicyLayer.Repository, "capabilities.execution", repository.Capabilities.Execution),
            ]);
        if (repository.Capabilities.Execution && !execution.Value)
        {
            diagnostics.Add(Warning(DiagnosticCodes.CapabilityNarrowed, "capabilities.execution", $"Execution is requested but not allowed ({execution.Source})."));
        }

        var pullRequests = And(
            [
                (PolicyLayer.Central, "autonomy.allow_pull_requests", central.Autonomy.AllowPullRequests),
                .. overrides.Where(o => o.Override.Autonomy?.AllowPullRequests is not null)
                    .Select(o => (PolicyLayer.CentralRepositoryOverride, $"repositories[{o.Index}].autonomy.allow_pull_requests", o.Override.Autonomy!.AllowPullRequests!.Value)),
                (execution.Source.Layer, execution.Source.Path, execution.Value),   // pull requests need execution; keep its real cause
                (PolicyLayer.Repository, "capabilities.pull_requests", repository.Capabilities.PullRequests),
            ]);
        if (repository.Capabilities.PullRequests && !pullRequests.Value)
        {
            diagnostics.Add(Warning(DiagnosticCodes.CapabilityNarrowed, "capabilities.pull_requests", $"Pull requests are requested but not allowed ({pullRequests.Source})."));
        }

        // ---- autonomy ----------------------------------------------------------------------------------------
        var autonomy = MinRisk(
            [
                (PolicyLayer.BuiltIn, "auto-authorize ceiling", invariants.AutoAuthorizeCeiling),
                (PolicyLayer.Central, "autonomy.max_auto_authorize", central.Autonomy.MaxAutoAuthorize),
                .. overrides.Where(o => o.Override.Autonomy?.RestrictMaxAutoAuthorize == true)
                    .Select(o => (PolicyLayer.CentralRepositoryOverride, $"repositories[{o.Index}].autonomy.max_auto_authorize", o.Override.Autonomy!.MaxAutoAuthorize)),
                (PolicyLayer.Repository, "risk.auto_authorize_max", repository.Risk.AutoAuthorizeMax),
            ]);
        if (Rank(repository.Risk.AutoAuthorizeMax) > Rank(autonomy.Value))
        {
            diagnostics.Add(Warning(DiagnosticCodes.AutonomyNarrowed, "risk.auto_authorize_max", $"Automatic authorization is lowered to '{Show(autonomy.Value)}' ({autonomy.Source})."));
        }

        // ---- providers and models ----------------------------------------------------------------------------
        var providers = new List<EffectiveProvider>();
        for (var i = 0; i < repository.Providers.Count; i++)
        {
            var requested = repository.Providers[i];
            if (!requested.Enabled)
            {
                continue;
            }

            if (central.Providers.FirstOrDefault(p => p.Id == requested.Id) is not { } allowed)
            {
                diagnostics.Add(Warning(DiagnosticCodes.ProviderNarrowed, $"providers[{i}]", $"Provider '{requested.Id}' is not allowed by the central policy and will not be used."));
                continue;
            }

            if (allowed.Kind != requested.Kind || allowed.Billing != requested.Billing)
            {
                diagnostics.Add(Warning(
                    DiagnosticCodes.ProviderMismatch,
                    $"providers[{i}]",
                    $"Provider '{requested.Id}' is declared as {KebabCase.Format(requested.Kind)}/{KebabCase.Format(requested.Billing)} but the central policy allows {KebabCase.Format(allowed.Kind)}/{KebabCase.Format(allowed.Billing)}; it will not be used."));
                continue;
            }

            var index = central.Providers.Select((p, n) => (p, n)).First(x => ReferenceEquals(x.p, allowed)).n;
            providers.Add(new EffectiveProvider(
                allowed.Id,
                allowed.Kind,
                allowed.Billing,
                allowed.CredentialEnvironmentVariable,
                allowed.Models,
                Shared(allowed.Limits, central.Budget.Currency, $"providers[{index}].budget.limits")));
        }

        EffectiveModelSelection Select(ModelSelection selection, string path)
        {
            var provider = selection.Provider;
            if (provider is not null && !providers.Exists(p => p.Id == provider))
            {
                diagnostics.Add(Warning(DiagnosticCodes.ProviderNarrowed, $"{path}.provider", $"Provider '{provider}' is not usable; the selection falls back to any usable provider."));
                provider = null;
            }

            var model = selection.Model;
            if (model is not null && !providers.Where(p => provider is null || p.Id == provider).Any(p => p.Models.Any(m => m.Id == model)))
            {
                diagnostics.Add(Warning(DiagnosticCodes.ModelNarrowed, $"{path}.model", $"Model '{model}' is not allowed by the central policy; the tier '{KebabCase.Format(selection.Tier)}' is used instead."));
                model = null;
            }

            return new EffectiveModelSelection(provider, selection.Tier, model, selection.ReasoningEffort);
        }

        var defaultModel = Select(repository.Models.Default, "models.default");
        var activityModels = repository.Models.Activities.OrderBy(a => a.Key).ToDictionary(a => a.Key, a => Select(a.Value, $"models.activities.{KebabCase.Format(a.Key)}"));

        // ---- budget ------------------------------------------------------------------------------------------
        var repoLimits = repository.Budget.Limits;
        var repoSetsMoney = repoLimits.PerTask is not null || repoLimits.PerRun is not null || repoLimits.Daily is not null || repoLimits.Monthly is not null;
        if (repoSetsMoney && repository.Budget.Currency != central.Budget.Currency)
        {
            diagnostics.Add(new ConfigurationDiagnostic(
                DiagnosticCodes.CurrencyMismatch,
                DiagnosticSeverity.Error,
                $"Repository budget is in {repository.Budget.Currency} but the central policy budget is in {central.Budget.Currency}; currencies are never converted.",
                "budget.currency"));
            return new EffectivePolicyResult(null, diagnostics);
        }

        var currency = central.Budget.Currency;
        Effective<Money> Limit(string key, Func<MoneyLimits, Money?> select)
        {
            var candidates = new List<(PolicyLayer, string, Money?)> { (PolicyLayer.Central, $"budget.limits.{key}", select(central.Budget.Limits)) };
            candidates.AddRange(overrides.Where(o => o.Override.Limits is not null).Select(o => (PolicyLayer.CentralRepositoryOverride, $"repositories[{o.Index}].budget.limits.{key}", select(o.Override.Limits!))));
            candidates.Add((PolicyLayer.Repository, $"budget.limits.{key}", select(repoLimits)));
            var result = MinMoney(candidates, currency, key);
            if (select(repoLimits) is { } requested && requested.Amount > result.Value.Amount)
            {
                diagnostics.Add(Warning(DiagnosticCodes.BudgetNarrowed, $"budget.limits.{key}", $"'{key}' {requested} is lowered to {result.Value} ({result.Source})."));
            }

            return result;
        }

        var organizationBudget = central.OrganizationId is { } organizationId && central.OrganizationLimits.IsSet
            ? new EffectiveOrganizationBudget(
                new Effective<string>(organizationId, new Provenance(PolicyLayer.Central, "organization.id")),
                Shared(central.OrganizationLimits, currency, "organization.budget.limits"))
            : null;

        var limits = new EffectiveMoneyLimits(
            new Effective<string>(currency, new Provenance(PolicyLayer.Central, "budget.currency")),
            Limit("per_task", l => l.PerTask),
            Limit("per_run", l => l.PerRun),
            Limit("daily", l => l.Daily),
            Limit("monthly", l => l.Monthly));

        // ---- network and commands ----------------------------------------------------------------------------
        var hosts = new Effective<IReadOnlyList<string>>(central.AllowedHosts, new Provenance(PolicyLayer.Central, "network.allowed_hosts"));
        var commands = new Dictionary<string, EffectiveCommand>(StringComparer.Ordinal);
        foreach (var (name, command) in repository.Commands.OrderBy(c => c.Key, StringComparer.Ordinal))
        {
            var network = And(
                [
                    (PolicyLayer.Central, "network.allowed_hosts", central.AllowedHosts.Count > 0),
                    (PolicyLayer.Repository, $"commands.{name}.network", command.Network),
                ]);
            if (command.Network && !network.Value)
            {
                diagnostics.Add(Warning(DiagnosticCodes.NetworkNarrowed, $"commands.{name}.network", $"Command '{name}' requests network access, but the central policy allows no hosts; it runs without network."));
            }

            commands[name] = new EffectiveCommand(command, network);
        }

        // ---- paths and risk ----------------------------------------------------------------------------------
        var writable = new WritablePathPolicy(PathPatternSet.Compile(repository.Paths.Allowed), PathPatternSet.Compile(repository.Paths.Forbidden));
        var scope = new PathScope(PathPatternSet.Compile(repository.Repository.Include), PathPatternSet.Compile(repository.Repository.Exclude));
        var riskRules = repository.Risk.Rules
            .Select((rule, i) => new EffectiveRiskRule(PathPatternSet.Compile(rule.Paths), rule.Minimum, new Provenance(PolicyLayer.Repository, $"risk.rules[{i}]")))
            .ToList();

        var policy = new EffectivePolicy
        {
            Repository = identity,
            CentralPolicyHash = central.ContentHash,
            Discovery = new(repository.Capabilities.Discovery, new Provenance(PolicyLayer.Repository, "capabilities.discovery")),
            Execution = execution,
            PullRequests = pullRequests,
            AutoAuthorizeMax = autonomy,
            RequiredApprovals = repository.Review.RequiredApprovals >= invariants.MinimumRequiredApprovals
                ? new(repository.Review.RequiredApprovals, new Provenance(PolicyLayer.Repository, "review.required_approvals"))
                : new(invariants.MinimumRequiredApprovals, new Provenance(PolicyLayer.BuiltIn, "minimum required approvals")),
            ReviewIntegrations = new(repository.Review.Integrations, new Provenance(PolicyLayer.Repository, "review.integrations")),
            Providers = providers,
            DefaultModel = defaultModel,
            ActivityModels = activityModels,
            Limits = limits,
            OrganizationBudget = organizationBudget,
            TokensPerTask = new(repository.Budget.Tokens.PerTask, new Provenance(PolicyLayer.Repository, "budget.tokens.per_task")),
            TokensPerRun = new(repository.Budget.Tokens.PerRun, new Provenance(PolicyLayer.Repository, "budget.tokens.per_run")),
            TaskTimeout = new(repository.Budget.Execution.TaskTimeout, new Provenance(PolicyLayer.Repository, "budget.execution.task_timeout")),
            RunTimeout = new(repository.Budget.Execution.RunTimeout, new Provenance(PolicyLayer.Repository, "budget.execution.run_timeout")),
            MaxConcurrentTasks = new(repository.Budget.Execution.MaxConcurrentTasks, new Provenance(PolicyLayer.Repository, "budget.execution.max_concurrent_tasks")),
            ReserveFraction = new(repository.Budget.ReserveFraction, new Provenance(PolicyLayer.Repository, "budget.reserve_fraction")),
            AnalysisScope = scope,
            Writable = writable,
            RiskRules = riskRules,
            AllowedHosts = hosts,
            Commands = commands,
            RequiredValidation = repository.Validation.Required,
            OptionalValidation = repository.Validation.Optional,
            DiscoveryCategories = repository.Discovery.Categories,
            MaxFindingsPerRun = new(repository.Discovery.MaxFindingsPerRun, new Provenance(PolicyLayer.Repository, "discovery.max_findings_per_run")),
            MinConfidence = new(repository.Discovery.MinConfidence, new Provenance(PolicyLayer.Repository, "discovery.min_confidence")),
            MaxOpenPullRequests = new(repository.PullRequests.MaxOpen, new Provenance(PolicyLayer.Repository, "pull_requests.max_open")),
            PullRequestSettings = repository.PullRequests,
            AutomaticMerge = new(invariants.AutomaticMergeAllowed, new Provenance(PolicyLayer.BuiltIn, "no automatic merge (ADR-0012)")),
        };
        return new EffectivePolicyResult(policy, diagnostics);
    }

    /// <summary>Logical AND; the deciding layer is the first (most authoritative) layer that says no, else the last that says yes.</summary>
    private static Effective<bool> And(IReadOnlyList<(PolicyLayer Layer, string Path, bool Value)> candidates)
    {
        foreach (var candidate in candidates.OrderBy(c => c.Layer))
        {
            if (!candidate.Value)
            {
                return new(false, new Provenance(candidate.Layer, candidate.Path));
            }
        }

        var last = candidates.OrderBy(c => c.Layer).Last();
        return new(true, new Provenance(last.Layer, last.Path));
    }

    /// <summary>
    /// Provider and organization totals are shared by every repository on a ledger, so only central policy sets them and
    /// there is nothing to combine: neither an override nor <c>.barc/config.yaml</c> may lower a total others share.
    /// </summary>
    private static EffectivePeriodLimits Shared(PeriodLimits shared, string currency, string path) => shared.IsSet
        ? new EffectivePeriodLimits(
            shared.Daily is { } d ? new Effective<Money>(new Money(d.Amount, currency), new Provenance(PolicyLayer.Central, $"{path}.daily")) : null,
            shared.Monthly is { } m ? new Effective<Money>(new Money(m.Amount, currency), new Provenance(PolicyLayer.Central, $"{path}.monthly")) : null)
        : EffectivePeriodLimits.None;

    /// <summary>Minimum of the set amounts; ties resolve to the most authoritative layer; nothing set means zero.</summary>
    private static Effective<Money> MinMoney(IReadOnlyList<(PolicyLayer Layer, string Path, Money? Value)> candidates, string currency, string key)
    {
        Effective<Money>? best = null;
        foreach (var (layer, path, value) in candidates.OrderBy(c => c.Layer))
        {
            if (value is { } v && (best is null || v.Amount < best.Value.Amount))
            {
                best = new(new Money(v.Amount, currency), new Provenance(layer, path));
            }
        }

        return best ?? new(new Money(0m, currency), new Provenance(PolicyLayer.BuiltIn, $"no layer sets budget.limits.{key}: no spending (fail closed)"));
    }

    /// <summary>Minimum automatic authorization; <see langword="null"/> ("none") is the most restrictive value.</summary>
    private static Effective<RiskLevel?> MinRisk(IReadOnlyList<(PolicyLayer Layer, string Path, RiskLevel? Value)> candidates)
    {
        var ordered = candidates.OrderBy(c => c.Layer).ToList();
        var best = ordered[0];
        foreach (var candidate in ordered.Skip(1))
        {
            if (Rank(candidate.Value) < Rank(best.Value))
            {
                best = candidate;
            }
        }

        return new(best.Value, new Provenance(best.Layer, best.Path));
    }

    private static int Rank(RiskLevel? level) => level is { } l ? (int)l : -1;

    private static string Show(RiskLevel? level) => level is { } l ? KebabCase.Format(l) : "none";

    private static ConfigurationDiagnostic Warning(string code, string path, string message) =>
        new(code, DiagnosticSeverity.Warning, message, path);
}

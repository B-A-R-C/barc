namespace Barc.Core.Providers;

/// <summary>
/// The integration style of an AI provider. The styles differ fundamentally in who controls the tool loop,
/// where credentials live and what BARC can observe; see docs/architecture/ai-providers.md and ADR-0007.
/// </summary>
public enum ProviderKind
{
    /// <summary>A stateless model API (request/response). BARC owns the tool loop and all tool execution.</summary>
    DirectApi = 0,

    /// <summary>A vendor agent SDK embedded in a process; the SDK runs the tool loop with BARC-supplied tools.</summary>
    AgentSdk = 1,

    /// <summary>A vendor coding CLI run as a subprocess inside the sandbox; the CLI runs its own tool loop.</summary>
    CodingCli = 2,

    /// <summary>A vendor-hosted coding agent operating on the vendor's infrastructure.</summary>
    HostedAgent = 3,
}

/// <summary>
/// How usage of a provider account is paid for. Allowances of different billing models are never interchangeable.
/// </summary>
public enum BillingModel
{
    /// <summary>Pay-as-you-go API usage, possibly partly covered by API credits.</summary>
    ApiUsage = 0,

    /// <summary>A seat or plan subscription with its own allowance and terms of use.</summary>
    Subscription = 1,

    /// <summary>An enterprise agreement with negotiated terms.</summary>
    EnterpriseContract = 2,

    /// <summary>Self-hosted inference with no per-request charge (compute cost is out of scope).</summary>
    SelfHosted = 3,
}

/// <summary>Abstract capability tier used by repository configuration instead of concrete model names.</summary>
/// <remarks>Operators map tiers to concrete models in central policy, so repositories never hardcode model names.</remarks>
public enum ModelTier
{
    /// <summary>Lowest cost; suitable for classification and summarization.</summary>
    Economy = 0,

    /// <summary>Balanced cost and capability.</summary>
    Standard = 1,

    /// <summary>Most capable available models.</summary>
    Frontier = 2,
}

/// <summary>Requested reasoning effort. Providers without an equivalent control ignore it and report so.</summary>
public enum ReasoningEffort
{
    /// <summary>Minimal reasoning.</summary>
    Low = 0,

    /// <summary>Moderate reasoning.</summary>
    Medium = 1,

    /// <summary>Extensive reasoning.</summary>
    High = 2,
}

/// <summary>The kind of work an AI model is asked to perform. Model selection is configured per activity.</summary>
public enum AgentActivity
{
    /// <summary>Analyzing the repository to produce findings.</summary>
    Discovery = 0,

    /// <summary>Turning findings into bounded plans.</summary>
    Planning = 1,

    /// <summary>Producing a change set for an authorized plan.</summary>
    Implementation = 2,

    /// <summary>Advisory review of a change set. Never counts as independent approval on its own.</summary>
    Review = 3,
}

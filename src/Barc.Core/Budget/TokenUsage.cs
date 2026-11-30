using System.Globalization;

namespace Barc.Core.Budget;

/// <summary>A dimension of usage that a price table can price.</summary>
public enum UsageDimension
{
    /// <summary>Input tokens not served from or written to a cache.</summary>
    Input = 0,

    /// <summary>Generated output tokens, including any reasoning tokens.</summary>
    Output = 1,

    /// <summary>Input tokens served from a prompt cache.</summary>
    CachedInput = 2,

    /// <summary>Input tokens written to a prompt cache.</summary>
    CacheWrite = 3,

    /// <summary>Reasoning tokens (a subset of <see cref="Output"/>; priced separately only if a provider does so).</summary>
    Reasoning = 4,

    /// <summary>A per-request charge, independent of tokens.</summary>
    Request = 5,
}

/// <summary>
/// Token usage of one or more model requests. A <see langword="null"/> component means "not reported" and is never
/// treated as zero, so that budget decisions downstream can fail closed.
/// </summary>
/// <remarks>
/// <para>Contract for adapters (components must not overlap):</para>
/// <list type="bullet">
/// <item><see cref="InputTokens"/>: input billed at the regular input rate, i.e. excluding cached and cache-write tokens.</item>
/// <item><see cref="CachedInputTokens"/>: input read from a prompt cache.</item>
/// <item><see cref="CacheWriteTokens"/>: input written to a prompt cache.</item>
/// <item><see cref="OutputTokens"/>: all generated tokens, <em>including</em> reasoning tokens.</item>
/// <item><see cref="ReasoningTokens"/>: the reasoning subset of <see cref="OutputTokens"/>, informational.</item>
/// </list>
/// <para>
/// Providers report these differently (some include cached tokens in their input count, some report reasoning
/// separately); adapters normalize to this contract, verified against current vendor documentation. A provider or
/// request without prompt caching reports the cache components as <c>0</c>, not as unknown.
/// </para>
/// </remarks>
public readonly record struct TokenUsage
{
    /// <summary>Initializes usage; every component must be non-negative or <see langword="null"/>.</summary>
    /// <param name="inputTokens">Regular input tokens.</param>
    /// <param name="outputTokens">Output tokens, including reasoning.</param>
    /// <param name="cachedInputTokens">Input tokens read from a cache.</param>
    /// <param name="cacheWriteTokens">Input tokens written to a cache.</param>
    /// <param name="reasoningTokens">Reasoning tokens (subset of output).</param>
    public TokenUsage(long? inputTokens, long? outputTokens, long? cachedInputTokens = null, long? cacheWriteTokens = null, long? reasoningTokens = null)
    {
        InputTokens = NonNegative(inputTokens, nameof(inputTokens));
        OutputTokens = NonNegative(outputTokens, nameof(outputTokens));
        CachedInputTokens = NonNegative(cachedInputTokens, nameof(cachedInputTokens));
        CacheWriteTokens = NonNegative(cacheWriteTokens, nameof(cacheWriteTokens));
        ReasoningTokens = NonNegative(reasoningTokens, nameof(reasoningTokens));
        if (ReasoningTokens > OutputTokens)
        {
            throw new ArgumentException("Reasoning tokens are a subset of output tokens and cannot exceed them.", nameof(reasoningTokens));
        }
    }

    /// <summary>Gets regular input tokens, or <see langword="null"/> if not reported.</summary>
    public long? InputTokens { get; }

    /// <summary>Gets output tokens (including reasoning), or <see langword="null"/> if not reported.</summary>
    public long? OutputTokens { get; }

    /// <summary>Gets input tokens read from a cache, or <see langword="null"/> if not reported.</summary>
    public long? CachedInputTokens { get; }

    /// <summary>Gets input tokens written to a cache, or <see langword="null"/> if not reported.</summary>
    public long? CacheWriteTokens { get; }

    /// <summary>Gets reasoning tokens (subset of output), or <see langword="null"/> if not reported.</summary>
    public long? ReasoningTokens { get; }

    /// <summary>
    /// Gets the total of the non-overlapping components (input + cached input + cache write + output), or
    /// <see langword="null"/> if any of them is unknown. Reasoning tokens are already part of output.
    /// </summary>
    public long? Total => InputTokens + CachedInputTokens + CacheWriteTokens + OutputTokens;

    /// <summary>Returns the quantity of <paramref name="dimension"/> for pricing; <see cref="UsageDimension.Request"/> is 1.</summary>
    /// <param name="dimension">The dimension.</param>
    /// <returns>The quantity, or <see langword="null"/> if not reported.</returns>
    public long? Quantity(UsageDimension dimension) => dimension switch
    {
        UsageDimension.Input => InputTokens,
        UsageDimension.Output => OutputTokens,
        UsageDimension.CachedInput => CachedInputTokens,
        UsageDimension.CacheWrite => CacheWriteTokens,
        UsageDimension.Reasoning => ReasoningTokens,
        UsageDimension.Request => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, "Unknown usage dimension."),
    };

    /// <summary>Adds two usages component-wise; a component unknown on either side is unknown in the result.</summary>
    /// <param name="left">The first usage.</param>
    /// <param name="right">The second usage.</param>
    public static TokenUsage operator +(TokenUsage left, TokenUsage right) => new(
        left.InputTokens + right.InputTokens,
        left.OutputTokens + right.OutputTokens,
        left.CachedInputTokens + right.CachedInputTokens,
        left.CacheWriteTokens + right.CacheWriteTokens,
        left.ReasoningTokens + right.ReasoningTokens);

    /// <summary>Adds two usages component-wise.</summary>
    /// <param name="left">The first usage.</param>
    /// <param name="right">The second usage.</param>
    public static TokenUsage Add(TokenUsage left, TokenUsage right) => left + right;

    /// <inheritdoc />
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture,
        $"input={Show(InputTokens)} cached_input={Show(CachedInputTokens)} cache_write={Show(CacheWriteTokens)} output={Show(OutputTokens)} reasoning={Show(ReasoningTokens)}");

    private static string Show(long? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "unknown";

    private static long? NonNegative(long? value, string name) =>
        value is < 0 ? throw new ArgumentOutOfRangeException(name, value, "Token counts must not be negative.") : value;
}

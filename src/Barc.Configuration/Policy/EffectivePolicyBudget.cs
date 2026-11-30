using Barc.Core.Budget;

namespace Barc.Configuration.Policy;

/// <summary>Bridges the effective policy (BARC-014) to the budget planner in <c>Barc.Core</c>.</summary>
public static class EffectivePolicyBudget
{
    /// <summary>Returns the budget limits of an effective policy. Money limits no layer sets are already zero.</summary>
    /// <param name="policy">The effective policy.</param>
    public static BudgetLimits ToBudgetLimits(this EffectivePolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        return new BudgetLimits(
            policy.Limits.PerTask.Value,
            policy.Limits.PerRun.Value,
            policy.Limits.Daily.Value,
            policy.Limits.Monthly.Value,
            policy.TokensPerTask.Value,
            policy.TokensPerRun.Value,
            policy.ReserveFraction.Value);
    }
}

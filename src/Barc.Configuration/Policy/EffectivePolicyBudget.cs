using Barc.Core.Budget;

namespace Barc.Configuration.Policy;

/// <summary>Bridges the effective policy (BARC-014) to the budget planner in <c>Barc.Core</c>.</summary>
public static class EffectivePolicyBudget
{
    /// <summary>
    /// Returns the budget limits of an effective policy. Per-repository money limits no layer sets are already zero;
    /// provider and organization totals are included only for the periods central policy sets.
    /// </summary>
    /// <param name="policy">The effective policy.</param>
    public static BudgetLimits ToBudgetLimits(this EffectivePolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        static PeriodLimits Shared(EffectivePeriodLimits limits) => new(limits.Daily?.Value, limits.Monthly?.Value);

        return new BudgetLimits(
            policy.Limits.PerTask.Value,
            policy.Limits.PerRun.Value,
            policy.Limits.Daily.Value,
            policy.Limits.Monthly.Value,
            policy.TokensPerTask.Value,
            policy.TokensPerRun.Value,
            policy.ReserveFraction.Value)
        {
            Providers = policy.Providers.Where(p => p.Limits.IsSet).ToDictionary(p => p.Id, p => Shared(p.Limits), StringComparer.Ordinal),
            Organization = policy.OrganizationBudget is { } organization ? new OrganizationLimits(organization.Id.Value, Shared(organization.Limits)) : null,
        };
    }
}

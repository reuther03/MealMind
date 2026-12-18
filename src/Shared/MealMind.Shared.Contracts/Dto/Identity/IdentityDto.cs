namespace MealMind.Shared.Contracts.Dto.Identity;

public record IdentityDto
{
    public string Id { get; init; } = null!;
    public string Username { get; init; } = null!;
    public string Email { get; init; } = null!;
    public string SubscriptionTier { get; init; } = null!;

    /// <summary>Stripe status of the paid plan (e.g. "active", "past_due"); null on the free plan.</summary>
    public string? SubscriptionStatus { get; init; }

    /// <summary>End of the current billing period - the plan renews or (if canceled in the portal) ends then.</summary>
    public DateTime? CurrentPeriodEnd { get; init; }

    /// <summary>True once the user has a Stripe customer - only then the billing portal can be opened.</summary>
    public bool HasBillingAccount { get; init; }
}

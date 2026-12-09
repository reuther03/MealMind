using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;

namespace MealMind.Modules.Identity.Application.Abstractions.Services;

public interface IStripeService
{
    Task<string> CreateCheckoutSessionAsync(Guid userId, SubscriptionTier subscriptionTier, string email);

    /// <summary>Stripe-hosted page where the customer cancels the subscription, changes the card or downloads invoices.</summary>
    Task<string> CreateBillingPortalSessionAsync(string stripeCustomerId);
}

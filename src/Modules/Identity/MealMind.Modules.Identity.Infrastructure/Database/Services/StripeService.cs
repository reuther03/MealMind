using MealMind.Modules.Identity.Application.Abstractions.Services;
using MealMind.Modules.Identity.Application.Options;
using MealMind.Shared.Abstractions.Exception;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace MealMind.Modules.Identity.Infrastructure.Database.Services;

public class StripeService : IStripeService
{
    private readonly StripeOptions _stripeOptions;

    public StripeService(IOptions<StripeOptions> stripeOptions)
    {
        _stripeOptions = stripeOptions.Value;
        StripeConfiguration.ApiKey = _stripeOptions.SecretKey;
    }

    public async Task<string> CreateCheckoutSessionAsync(Guid userId, SubscriptionTier subscriptionTier, string email)
    {
        var amount = subscriptionTier switch
        {
            SubscriptionTier.Standard => _stripeOptions.StandardMonthly,
            SubscriptionTier.Premium => _stripeOptions.PremiumMonthly,
            _ => throw new ArgumentOutOfRangeException(nameof(subscriptionTier), "Invalid subscription tier")
        };

        var options = new SessionCreateOptions
        {
            PaymentMethodTypes = ["card"],
            LineItems =
            [
                new SessionLineItemOptions
                {
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = "usd",
                        ProductData = new SessionLineItemPriceDataProductDataOptions
                        {
                            Name = $"{subscriptionTier} Subscription",
                            Description = "Monthly subscription for MealMind"
                        },
                        UnitAmount = (long)(amount * 100),
                        Recurring = new SessionLineItemPriceDataRecurringOptions
                        {
                            Interval = "month"
                        }
                    },
                    Quantity = 1
                }
            ],
            Mode = "subscription",
            // Back to the client profile page - the tier itself is updated by the webhook, not by this redirect.
            SuccessUrl = $"{ClientUrl}/profile?payment=success",
            CancelUrl = $"{ClientUrl}/profile?payment=cancel",
            // A new Stripe customer per checkout (not reusing the old one): the webhook handlers find the user by customer id
            // only, so a late event of an old, canceled subscription must not match the new one.
            CustomerEmail = email,
            Metadata = new Dictionary<string, string>
            {
                { "userId", userId.ToString() },
                { "subscriptionTier", subscriptionTier.ToString() }
            },
            SubscriptionData = new SessionSubscriptionDataOptions
            {
                Metadata = new Dictionary<string, string>
                {
                    { "userId", userId.ToString() },
                    { "subscriptionTier", subscriptionTier.ToString() }
                }
            }
        };

        var service = new SessionService();
        var session = await CallStripeAsync(() => service.CreateAsync(options));

        return session.Url;
    }

    public async Task<string> CreateBillingPortalSessionAsync(string stripeCustomerId)
    {
        // Requires the Customer Portal to be activated once in the Stripe dashboard (Settings > Billing > Customer portal).
        var service = new Stripe.BillingPortal.SessionService();
        var session = await CallStripeAsync(() => service.CreateAsync(new Stripe.BillingPortal.SessionCreateOptions
        {
            Customer = stripeCustomerId,
            ReturnUrl = $"{ClientUrl}/profile"
        }));

        return session.Url;
    }

    private string ClientUrl => _stripeOptions.ClientUrl.TrimEnd('/');

    // Stripe errors (e.g. customer portal not activated in the dashboard, unknown customer) become a 400 with Stripe's message
    // instead of an unhandled 500 - DomainException is turned into BadRequest by the LoggingDecorator.
    private static async Task<T> CallStripeAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (StripeException ex)
        {
            throw new DomainException($"Payment provider error: {ex.StripeError?.Message ?? ex.Message}");
        }
    }
}
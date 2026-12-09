namespace MealMind.Modules.Identity.Application.Options;

public class StripeOptions
{
    public const string SectionName = "stripe";

    public string PublishableKey { get; init; } = null!;
    public string SecretKey { get; init; } = null!;
    public string WebhookSecret { get; init; } = null!;
    public double StandardMonthly { get; init; }
    public double PremiumMonthly { get; init; }

    /// <summary>Base URL of the web client - Stripe sends the user back there after checkout or the billing portal.</summary>
    public string ClientUrl { get; init; } = "http://localhost:5002";
}
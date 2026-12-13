using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;

namespace MealMind.Modules.AiChat.Domain.AiUsage;

/// <summary>
/// Daily limits per tier. Derived from the tier instead of being stored on the user,
/// so changing a number here applies to everyone without a data migration.
/// </summary>
public static class AiUsageLimits
{
    public static int For(SubscriptionTier tier, AiUsageKind kind) => (kind, tier) switch
    {
        (AiUsageKind.Chat, SubscriptionTier.Free) => 10,
        (AiUsageKind.Chat, SubscriptionTier.Standard) => 50,
        (AiUsageKind.Chat, SubscriptionTier.Premium) => 100,

        // First analyses and corrections together.
        (AiUsageKind.ImageAnalysis, SubscriptionTier.Free) => 0,
        (AiUsageKind.ImageAnalysis, SubscriptionTier.Standard) => 10,
        (AiUsageKind.ImageAnalysis, SubscriptionTier.Premium) => 30,

        (AiUsageKind.FoodCreation, SubscriptionTier.Free) => 3,
        (AiUsageKind.FoodCreation, SubscriptionTier.Standard) => 10,
        (AiUsageKind.FoodCreation, SubscriptionTier.Premium) => 30,

        (AiUsageKind.FoodTags, _) => 20,

        _ => throw new ArgumentOutOfRangeException(nameof(kind), $"No daily limit for {kind} on {tier}.")
    };
}

using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;

namespace MealMind.Modules.AiChat.Tests.Unit.User;

public class AiUsageLimitsTest
{
    [Test]
    [Arguments(AiUsageKind.Chat, 10, 50, 100)]
    [Arguments(AiUsageKind.ImageAnalysis, 0, 10, 30)]
    [Arguments(AiUsageKind.FoodCreation, 3, 10, 30)]
    [Arguments(AiUsageKind.FoodTags, 20, 20, 20)]
    public async Task For_ShouldReturnDailyLimitOfTier(AiUsageKind kind, int free, int standard, int premium)
    {
        await Assert.That(AiUsageLimits.For(SubscriptionTier.Free, kind)).IsEqualTo(free);
        await Assert.That(AiUsageLimits.For(SubscriptionTier.Standard, kind)).IsEqualTo(standard);
        await Assert.That(AiUsageLimits.For(SubscriptionTier.Premium, kind)).IsEqualTo(premium);
    }

    [Test]
    public async Task For_WhenKindIsTotal_ShouldThrow()
    {
        await Assert.That(() => AiUsageLimits.For(SubscriptionTier.Premium, AiUsageKind.Total))
            .Throws<ArgumentOutOfRangeException>();
    }
}

namespace MealMind.Modules.AiChat.Domain.AiUsage;

public enum AiUsageKind
{
    Chat,
    ImageAnalysis,
    FoodCreation,
    FoodTags,

    /// <summary>All calls of the whole application, kept in one technical row (<see cref="AiUsage.AppUserId"/>).</summary>
    Total
}

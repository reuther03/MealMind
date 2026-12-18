namespace MealMind.Modules.AiChat.Domain.AiUsage;

/// <summary>
/// Number of AI calls of one kind made by one user on one UTC day. Key: (UserId, Day, Kind).
/// Rows are written only with atomic SQL in AiUsageLimiter - reading the count, adding one and saving it
/// would let parallel requests through.
/// </summary>
public class AiUsage
{
    /// <summary>Owner of the <see cref="AiUsageKind.Total"/> row. Not a real user, so the table has no foreign key to AiChatUsers.</summary>
    public static readonly Guid AppUserId = Guid.Empty;

    public Guid UserId { get; private set; }
    public DateOnly Day { get; private set; }
    public AiUsageKind Kind { get; private set; }
    public int Count { get; private set; }

    private AiUsage()
    {
    }
}

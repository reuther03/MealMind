using MealMind.Shared.Abstractions.Exception;
using MealMind.Shared.Abstractions.Kernel.Primitives;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;

namespace MealMind.Modules.AiChat.Domain.AiChatUser;

public class AiChatUser : AggregateRoot<UserId>
{
    public SubscriptionTier Tier { get; private set; }
    public int ActiveConversations { get; private set; }
    public int ConversationsLimit { get; private set; }
    public int ConversationsMessagesHistoryDaysLimit { get; private set; }
    public int DocumentsLimit { get; private set; }
    public int PromptTokensLimit { get; private set; }
    public int ResponseTokensLimit { get; private set; }
    public bool CanExportData { get; private set; }
    public bool CanUseAdvancedPrompts { get; private set; }
    public int ImageAnalysisCorrectionPromptLimit { get; private set; }
    public DateTime StartDate { get; private set; }
    public DateTime? EndDate { get; private set; }

    public bool CanStartConversation => ActiveConversations < ConversationsLimit;

    private AiChatUser()
    {
    }

    private AiChatUser(
        UserId id,
        SubscriptionTier tier,
        int activeConversations,
        int conversationsLimit,
        int conversationsMessagesHistoryDaysLimit,
        int documentsLimit,
        int promptTokensLimit,
        int responseTokensLimit,
        bool canExportData,
        bool canUseAdvancedPrompts,
        int imageAnalysisCorrectionPromptLimit,
        DateTime startDate,
        DateTime? endDate = null)
        : base(id)
    {
        Tier = tier;
        ActiveConversations = activeConversations;
        ConversationsLimit = conversationsLimit;
        ConversationsMessagesHistoryDaysLimit = conversationsMessagesHistoryDaysLimit;
        DocumentsLimit = documentsLimit;
        PromptTokensLimit = promptTokensLimit;
        ResponseTokensLimit = responseTokensLimit;
        CanExportData = canExportData;
        CanUseAdvancedPrompts = canUseAdvancedPrompts;
        ImageAnalysisCorrectionPromptLimit = imageAnalysisCorrectionPromptLimit;
        StartDate = startDate;
        EndDate = endDate;
    }

    public static AiChatUser Create(UserId userId)
        => new(
            userId,
            SubscriptionTier.Free,
            0,
            2,
            7,
            1,
            200,
            200,
            false,
            false,
            0,
            DateTime.UtcNow);

    public void IncrementActiveConversations()
    {
        if (!CanStartConversation)
            throw new DomainException($"User has reached the maximum number of active conversations ({ConversationsLimit}).");

        ActiveConversations++;
    }


    public void ChangeTier(SubscriptionTier tier)
    {
        Tier = tier;
        switch (tier)
        {
            case SubscriptionTier.Free:
                Tier = tier;
                ConversationsLimit = 2;
                ConversationsMessagesHistoryDaysLimit = 7;
                DocumentsLimit = 1;
                PromptTokensLimit = 200;
                ResponseTokensLimit = 200;
                CanExportData = false;
                CanUseAdvancedPrompts = false;
                ImageAnalysisCorrectionPromptLimit = 0;
                break;
            case SubscriptionTier.Standard:
                Tier = tier;
                ConversationsLimit = 5;
                ConversationsMessagesHistoryDaysLimit = 30;
                DocumentsLimit = 5;
                PromptTokensLimit = 500;
                ResponseTokensLimit = 500;
                CanExportData = true;
                CanUseAdvancedPrompts = false;
                ImageAnalysisCorrectionPromptLimit = 3;
                break;
            case SubscriptionTier.Premium:
                Tier = tier;
                ConversationsLimit = 20;
                ConversationsMessagesHistoryDaysLimit = 90;
                DocumentsLimit = 20;
                PromptTokensLimit = 1000;
                ResponseTokensLimit = 1000;
                CanExportData = true;
                CanUseAdvancedPrompts = true;
                ImageAnalysisCorrectionPromptLimit = 10;
                break;
            default:
                return;
        }

        StartDate = DateTime.UtcNow;
    }
}
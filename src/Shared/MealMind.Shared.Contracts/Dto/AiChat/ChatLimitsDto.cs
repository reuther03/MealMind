namespace MealMind.Shared.Contracts.Dto.AiChat;

public sealed record ChatLimitsDto(int ActiveConversations, int ConversationsLimit, bool CanStartConversation);

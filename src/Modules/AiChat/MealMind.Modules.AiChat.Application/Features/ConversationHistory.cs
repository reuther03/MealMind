using MealMind.Modules.AiChat.Domain.AiChatUser;
using MealMind.Modules.AiChat.Domain.Conversation;
using MealMind.Shared.Contracts.Dto.AiChat;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;

namespace MealMind.Modules.AiChat.Application.Features;

public static class ConversationHistory
{
    public static List<ChatMessageContent> Build(Conversation conversation, AiChatUser user)
    {
        var cutoff = DateTime.UtcNow.AddDays(-user.ConversationsMessagesHistoryDaysLimit);
        var messages = conversation.ChatMessages
            .Where(x => x.Role != AiChatRole.System && x.CreatedAt >= cutoff)
            .OrderBy(x => x.CreatedAt)
            .ThenBy(x => x.Role == AiChatRole.Assistant)
            .ToList();

        if (messages.Count == 0)
            return [];

        var lastQuestion = messages.FindLastIndex(x => x.Role == AiChatRole.User);
        var start = lastQuestion >= 0 ? lastQuestion : messages.Count - 1;
        var remaining = 4 * user.PromptTokensLimit;

        // Always include the latest question and its answers, even when they exhaust the budget.
        for (var index = start; index < messages.Count; index++)
            remaining -= AiTokenCounter.Count(messages[index].Content);

        while (start > 0 && remaining >= 0)
        {
            var tokens = AiTokenCounter.Count(messages[start - 1].Content);
            if (tokens > remaining)
                break;

            remaining -= tokens;
            start--;
        }

        if (conversation.ChatMessages.Any(x => x.Role == AiChatRole.User))
        {
            while (start < messages.Count && messages[start].Role == AiChatRole.Assistant)
                start++;
        }

        return messages.Skip(start)
            .Select(x => new ChatMessageContent(new AuthorRole(x.Role.ToString()), x.Content))
            .ToList();
    }
}

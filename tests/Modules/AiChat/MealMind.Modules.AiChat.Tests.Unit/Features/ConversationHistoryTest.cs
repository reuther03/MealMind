using MealMind.Modules.AiChat.Application.Features;
using MealMind.Modules.AiChat.Domain.AiChatUser;
using MealMind.Modules.AiChat.Domain.Conversation;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Contracts.Dto.AiChat;

namespace MealMind.Modules.AiChat.Tests.Unit.Features;

public class ConversationHistoryTest
{
    private readonly AiChatUser _user = AiChatUser.Create(UserId.New());
    private readonly Conversation _conversation;

    public ConversationHistoryTest() => _conversation = Conversation.Create(_user.Id);

    [Test]
    public async Task Build_ShouldDropOldestExchangeAndSystemMessages()
    {
        AddExchange(_conversation, Words(810), "Old answer");
        AddExchange(_conversation, "Second question", "Second answer");
        AddExchange(_conversation, "Last question", "Last answer");
        _conversation.AddMessage(AiChatMessage.Create(_conversation.Id, AiChatRole.System, "System prompt", Guid.Empty));

        await AssertHistoryAsync("Second question", "Second answer", "Last question", "Last answer");
    }

    [Test]
    public async Task Build_ShouldKeepLastExchangeWhenOverBudget()
    {
        var longAnswer = Words(810);
        AddExchange(_conversation, "Old question", "Old answer");
        AddExchange(_conversation, "Last question", longAnswer);

        await AssertHistoryAsync("Last question", longAnswer);
    }

    [Test]
    public async Task Build_ShouldStopAtFirstMessageThatDoesNotFit()
    {
        AddExchange(_conversation, "Old question", "Old answer");
        AddExchange(_conversation, "Middle question", Words(810));
        AddExchange(_conversation, "Last question", "Last answer");

        await AssertHistoryAsync("Last question", "Last answer");
    }

    [Test]
    public async Task Build_ShouldKeepAssistantOnlyHistory()
    {
        _conversation.AddMessage(AiChatMessage.Create(_conversation.Id, AiChatRole.Assistant, "Welcome", Guid.Empty));

        await AssertHistoryAsync("Welcome");
    }

    [Test]
    [Arguments(SubscriptionTier.Free, 810, false)]
    [Arguments(SubscriptionTier.Standard, 810, true)]
    [Arguments(SubscriptionTier.Standard, 2010, false)]
    [Arguments(SubscriptionTier.Premium, 2010, true)]
    public async Task Build_ShouldUseCurrentPlanBudget(SubscriptionTier tier, int oldAnswerTokens, bool includesOldExchange)
    {
        _user.ChangeTier(tier);
        var oldAnswer = Words(oldAnswerTokens);
        AddExchange(_conversation, "Old question", oldAnswer);
        AddExchange(_conversation, "Last question", "Last answer");

        if (includesOldExchange)
            await AssertHistoryAsync("Old question", oldAnswer, "Last question", "Last answer");
        else
            await AssertHistoryAsync("Last question", "Last answer");
    }

    [Test]
    public async Task Build_ShouldExcludeExpiredMessagesAndOrderQuestionBeforeAnswerAtSameTime()
    {
        var now = DateTime.UtcNow;
        var question = AddMessageAt(AiChatRole.User, "Old question", now.AddDays(-_user.ConversationsMessagesHistoryDaysLimit - 1));
        AddMessageAt(AiChatRole.Assistant, "Orphaned answer", now.AddDays(-1), question.Id);
        var recentQuestion = AiChatMessage.Create(_conversation.Id, AiChatRole.User, "Last question", Guid.Empty);
        AddMessageAt(AiChatRole.Assistant, "Last answer", recentQuestion.CreatedAt, recentQuestion.Id);
        _conversation.AddMessage(recentQuestion);

        await AssertHistoryAsync("Last question", "Last answer");
    }

    internal static void AddExchange(Conversation conversation, string question, string answer)
    {
        var userMessage = AiChatMessage.Create(conversation.Id, AiChatRole.User, question, Guid.Empty);
        conversation.AddMessage(userMessage);
        conversation.AddMessage(AiChatMessage.Create(conversation.Id, AiChatRole.Assistant, answer, userMessage.Id));
    }

    internal static string Words(int count) => string.Concat(Enumerable.Repeat(" x", count));

    private AiChatMessage AddMessageAt(AiChatRole role, string content, DateTime createdAt, Guid replyTo = default)
    {
        var message = AiChatMessage.Create(_conversation.Id, role, content, replyTo);
        typeof(AiChatMessage).GetProperty(nameof(AiChatMessage.CreatedAt))!.SetValue(message, createdAt);
        _conversation.AddMessage(message);
        return message;
    }

    private async Task AssertHistoryAsync(params string[] expected)
    {
        var messages = ConversationHistory.Build(_conversation, _user);
        await Assert.That(messages.Select(x => x.Content).SequenceEqual(expected)).IsTrue();
    }
}

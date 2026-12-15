using MealMind.Modules.AiChat.Domain.Conversation;
using MealMind.Shared.Abstractions.Kernel.Database;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;

namespace MealMind.Modules.AiChat.Application.Abstractions.Database;

public interface IConversationRepository : IRepository<Conversation>
{
    Task<Conversation?> GetByIdAsync(Guid aiChatUserId, Guid id, CancellationToken cancellationToken = default);
    Task<int> CountAsync(UserId userId, CancellationToken cancellationToken = default);

    /// <summary>Deletes the conversation with its messages right away, without CommitAsync. False when this user has no such conversation.</summary>
    Task<bool> DeleteAsync(UserId userId, ConversationId id, CancellationToken cancellationToken = default);
}

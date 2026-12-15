using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Domain.Conversation;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Contracts.Dto.AiChat;
using MealMind.Shared.Infrastructure.Postgres;
using Microsoft.EntityFrameworkCore;

namespace MealMind.Modules.AiChat.Infrastructure.Database.Repositories;

internal class ConversationRepository : Repository<Conversation, AiChatDbContext>, IConversationRepository
{
    private readonly AiChatDbContext _dbContext;

    public ConversationRepository(AiChatDbContext dbContext) : base(dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Conversation?> GetByIdAsync(Guid aiChatUserId, Guid id, CancellationToken cancellationToken = default)
        => await _dbContext.ChatConversations
            .Include(x => x.ChatMessages)
            .Where(x => x.UserId == UserId.From(aiChatUserId))
            .FirstOrDefaultAsync(x => x.Id == ConversationId.From(id), cancellationToken);

    public async Task<int> CountAsync(UserId userId, CancellationToken cancellationToken = default)
        => await _dbContext.ChatConversations.CountAsync(x => x.UserId == userId, cancellationToken);

    // One SQL DELETE with the owner in the condition; the database removes the messages (cascade).
    public async Task<bool> DeleteAsync(UserId userId, ConversationId id, CancellationToken cancellationToken = default)
        => await _dbContext.ChatConversations
            .Where(x => x.Id == id && x.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken) > 0;
}

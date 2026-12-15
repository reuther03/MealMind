using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Shared.Abstractions.QueriesAndCommands.Queries;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.AiChat;
using MealMind.Shared.Contracts.Result;

namespace MealMind.Modules.AiChat.Application.Features.Queries.GetChatLimitsQuery;

public record GetChatLimitsQuery : IQuery<ChatLimitsDto>
{
    public sealed class Handler : IQueryHandler<GetChatLimitsQuery, ChatLimitsDto>
    {
        private readonly IAiChatUserRepository _aiChatUserRepository;
        private readonly IConversationRepository _conversationRepository;
        private readonly IUserService _userService;

        public Handler(IAiChatUserRepository aiChatUserRepository, IConversationRepository conversationRepository, IUserService userService)
        {
            _aiChatUserRepository = aiChatUserRepository;
            _conversationRepository = conversationRepository;
            _userService = userService;
        }

        public async Task<Result<ChatLimitsDto>> Handle(GetChatLimitsQuery query, CancellationToken cancellationToken = default)
        {
            if (_userService.UserId is null)
                return Result<ChatLimitsDto>.Unauthorized("User is not authenticated.");

            var user = await _aiChatUserRepository.GetByUserIdAsync(_userService.UserId, cancellationToken);
            if (user is null)
                return Result<ChatLimitsDto>.NotFound("AI Chat user not found.");

            var activeConversations = await _conversationRepository.CountAsync(user.Id, cancellationToken);

            return Result<ChatLimitsDto>.Ok(new ChatLimitsDto(activeConversations, user.ConversationsLimit,
                user.CanStartConversation(activeConversations)));
        }
    }
}

using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Shared.Abstractions.QueriesAndCommands.Commands;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Result;

namespace MealMind.Modules.AiChat.Application.Features.Commands.DeleteConversationCommand;

public record DeleteConversationCommand(Guid ConversationId) : ICommand<bool>
{
    public sealed class Handler : ICommandHandler<DeleteConversationCommand, bool>
    {
        private readonly IConversationRepository _conversationRepository;
        private readonly IUserService _userService;

        public Handler(IConversationRepository conversationRepository, IUserService userService)
        {
            _conversationRepository = conversationRepository;
            _userService = userService;
        }

        public async Task<Result<bool>> Handle(DeleteConversationCommand command, CancellationToken cancellationToken)
        {
            if (_userService.UserId is null)
                return Result<bool>.Unauthorized("User is not authenticated.");

            var deleted = await _conversationRepository.DeleteAsync(_userService.UserId, command.ConversationId, cancellationToken);

            return deleted
                ? Result<bool>.Ok(true)
                : Result<bool>.NotFound("Conversation not found.");
        }
    }
}

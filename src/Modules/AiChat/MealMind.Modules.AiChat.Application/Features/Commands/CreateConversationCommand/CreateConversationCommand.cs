using System.Text.Json;
using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Application.Options;
using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Modules.AiChat.Domain.Conversation;
using MealMind.Shared.Abstractions.QueriesAndCommands.Commands;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.AiChat;
using MealMind.Shared.Contracts.Result;
using Microsoft.Extensions.Options;

namespace MealMind.Modules.AiChat.Application.Features.Commands.CreateConversationCommand;

public record CreateConversationCommand(string Prompt) : ICommand<StructuredResponse>
{
    public sealed class Handler : ICommandHandler<CreateConversationCommand, StructuredResponse>
    {
        private readonly IAiChatService _aiChatService;
        private readonly IAiUsageLimiter _aiUsageLimiter;
        private readonly IConversationRepository _conversationRepository;
        private readonly IAiChatUserRepository _aiChatUserRepository;
        private readonly IUserService _userService;
        private readonly IDocumentRepository _documentRepository;
        private readonly IEmbeddingService _embeddingService;
        private readonly IOptionsSnapshot<ConfigOptions> _configOptions;
        private readonly IUnitOfWork _unitOfWork;

        public Handler(IConversationRepository conversationRepository, IAiChatUserRepository aiChatUserRepository,
            IUserService userService,
            IDocumentRepository documentRepository,
            IEmbeddingService embeddingService,
            IOptionsSnapshot<ConfigOptions> configOptions,
            IUnitOfWork unitOfWork, IAiChatService aiChatService, IAiUsageLimiter aiUsageLimiter)
        {
            _conversationRepository = conversationRepository;
            _aiChatUserRepository = aiChatUserRepository;
            _userService = userService;
            _documentRepository = documentRepository;
            _embeddingService = embeddingService;
            _configOptions = configOptions;

            _unitOfWork = unitOfWork;
            _aiChatService = aiChatService;
            _aiUsageLimiter = aiUsageLimiter;
        }

        public async Task<Result<StructuredResponse>> Handle(CreateConversationCommand command, CancellationToken cancellationToken)
        {
            if (_userService.UserId is null)
                return Result<StructuredResponse>.Unauthorized("User is not authenticated.");

            var aiUser = await _aiChatUserRepository.GetByUserIdAsync(_userService.UserId, cancellationToken);
            if (aiUser is null)
                return Result<StructuredResponse>.NotFound("user not found.");

            if (!aiUser.CanStartConversation)
            {
                return Result<StructuredResponse>.BadRequest("Active conversations limit exceeded.");
            }

            var conversation = Conversation.Create(aiUser.Id);

            const string systemInstruction =
                """
                Your are a helpful assistant that helps users to plan their meals and nutrition. Provide recipes, nutritional information,
                and meal suggestions based on user preferences and dietary needs.
                """;

            var aiChatSystemMessage = AiChatMessage.Create(conversation.Id, AiChatRole.System, systemInstruction, Guid.Empty);
            conversation.AddMessage(aiChatSystemMessage);

            if (AiTokenCounter.Count(command.Prompt) > aiUser.PromptTokensLimit)
                return Result<StructuredResponse>.BadRequest(AiTokenCounter.PromptLimitMessage);

            var userInputEmbeddings = await _embeddingService.GenerateQueryEmbeddingAsync(command.Prompt, cancellationToken);
            var relevantDocuments = await _documentRepository.GetRelevantDocumentsAsync(userInputEmbeddings.ToArray(), maxDistance: _configOptions.Value.MaxDistance, cancellationToken: cancellationToken);

            if (!relevantDocuments.Any())
                return Result<StructuredResponse>.BadRequest("No relevant documents found.");

            var documentsText = string.Join("\n\n",
                relevantDocuments.Select(x => $"Content: {x.Content}"));

            var aiChatUserMessage = AiChatMessage.Create(conversation.Id, AiChatRole.User, command.Prompt, aiChatSystemMessage.Id);

            conversation.AddMessage(aiChatUserMessage);

            // No history yet: the service adds the instructions and the question itself.
            var aiResult = await _aiUsageLimiter.ExecuteAsync(aiUser.Id, aiUser.Tier, AiUsageKind.Chat,
                () => _aiChatService.GenerateStructuredResponseAsync(
                    command.Prompt,
                    documentsText,
                    [],
                    aiUser.ResponseTokensLimit,
                    cancellationToken
                ), cancellationToken);

            if (!aiResult.IsSuccess)
                return aiResult;

            var response = aiResult.Value!;
            var responseString = JsonSerializer.Serialize(response, AssistantResponseJson.Options);

            var assistantMessage = AiChatMessage.Create(conversation.Id, AiChatRole.Assistant, responseString, aiChatUserMessage.Id);
            conversation.AddMessage(assistantMessage);

            conversation.SetTitle(response.Title);

            // Only after a successful answer: nothing ever lowers this counter, so a failed call must not use up a conversation.
            aiUser.IncrementActiveConversations();

            await _conversationRepository.AddAsync(conversation, cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);

            return Result.Ok(response with { ConversationId = conversation.Id });
        }
    }
}

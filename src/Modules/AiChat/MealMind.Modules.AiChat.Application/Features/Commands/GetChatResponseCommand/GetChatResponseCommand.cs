using System.Text.Json;
using System.Text.Json.Serialization;
using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Modules.AiChat.Domain.Conversation;
using MealMind.Shared.Abstractions.QueriesAndCommands.Commands;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.AiChat;
using MealMind.Shared.Contracts.Result;

namespace MealMind.Modules.AiChat.Application.Features.Commands.GetChatResponseCommand;

public record GetChatResponseCommand(
    [property: JsonIgnore]
    Guid ConversationId,
    string Prompt) : ICommand<StructuredResponse>
{
    public sealed class Handler : ICommandHandler<GetChatResponseCommand, StructuredResponse>
    {
        private readonly IConversationRepository _conversationRepository;
        private readonly IDocumentRepository _documentRepository;
        private readonly IAiChatUserRepository _aiChatUserRepository;
        private readonly IUserService _userService;
        private readonly IEmbeddingService _embeddingService;
        private readonly IAiChatService _responseManager;
        private readonly IAiUsageLimiter _aiUsageLimiter;
        private readonly IUnitOfWork _unitOfWork;


        public Handler(
            IConversationRepository conversationRepository,
            IDocumentRepository documentRepository,
            IAiChatUserRepository aiChatUserRepository,
            IUserService userService,
            IEmbeddingService embeddingService,
            IAiChatService responseManager,
            IUnitOfWork unitOfWork, IAiUsageLimiter aiUsageLimiter)
        {
            _conversationRepository = conversationRepository;
            _documentRepository = documentRepository;
            _aiChatUserRepository = aiChatUserRepository;
            _userService = userService;
            _embeddingService = embeddingService;
            _responseManager = responseManager;
            _aiUsageLimiter = aiUsageLimiter;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<StructuredResponse>> Handle(GetChatResponseCommand request, CancellationToken cancellationToken)
        {
            var aiUser = await _aiChatUserRepository.GetByUserIdAsync(_userService.UserId!, cancellationToken);
            if (aiUser is null)
                return Result<StructuredResponse>.NotFound("AI Chat user not found.");

            var conversation = await _conversationRepository.GetByIdAsync(aiUser.Id, request.ConversationId, cancellationToken);
            if (conversation is null)
                return Result<StructuredResponse>.NotFound("Conversation not found.");

            if (AiTokenCounter.Count(request.Prompt) > aiUser.PromptTokensLimit)
                return Result<StructuredResponse>.BadRequest(AiTokenCounter.PromptLimitMessage);

            var chatMessages = ConversationHistory.Build(conversation, aiUser);

            var userInputEmbeddings = await _embeddingService.GenerateQueryEmbeddingAsync(request.Prompt, cancellationToken);
            var relevantDocuments = await _documentRepository.GetRelevantDocumentsAsync(userInputEmbeddings.ToArray(), cancellationToken: cancellationToken);

            if (!relevantDocuments.Any())
                return Result<StructuredResponse>.BadRequest("No relevant documents found.");

            var documentsText = string.Join("\n\n",
                relevantDocuments.Select(x => $"Content: {x.Content}"));

            // think about reasoning of response for example free vs paid user free have low all the time and paid can choose
            var aiResult = await _aiUsageLimiter.ExecuteAsync(aiUser.Id, aiUser.Tier, AiUsageKind.Chat,
                () => _responseManager.GenerateStructuredResponseAsync(
                    request.Prompt,
                    documentsText,
                    chatMessages,
                    aiUser.ResponseTokensLimit,
                    cancellationToken
                ), cancellationToken);

            if (!aiResult.IsSuccess)
                return aiResult;

            var response = aiResult.Value!;
            var responseString = JsonSerializer.Serialize(response, AssistantResponseJson.Options);

            var aiChatMessage = AiChatMessage.Create(conversation.Id, AiChatRole.User, request.Prompt, conversation.GetRecentMessage().Id);
            conversation.AddMessage(aiChatMessage);

            var assistantMessage = AiChatMessage.Create(conversation.Id, AiChatRole.Assistant, responseString, aiChatMessage.Id);
            conversation.AddMessage(assistantMessage);

            await _unitOfWork.CommitAsync(cancellationToken);

            return Result.Ok(response with { ConversationId = conversation.Id });
        }
    }
}

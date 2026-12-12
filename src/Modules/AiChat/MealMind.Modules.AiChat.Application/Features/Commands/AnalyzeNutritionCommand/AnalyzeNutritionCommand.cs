using System.Text.Json;
using System.Text.Json.Serialization;
using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Domain.Conversation;
using MealMind.Shared.Abstractions.QueriesAndCommands.Commands;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.AiChat;
using MealMind.Shared.Contracts.Result;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using SharpToken;

namespace MealMind.Modules.AiChat.Application.Features.Commands.AnalyzeNutritionCommand;

public record AnalyzeNutritionCommand(
    [property: JsonIgnore]
    Guid ConversationId,
    string Prompt,
    int Weeks = 1
) : ICommand<StructuredResponse>
{
    public sealed class Handler : ICommandHandler<AnalyzeNutritionCommand, StructuredResponse>
    {
        private readonly INutritionSummaryService _nutritionSummaryService;
        private readonly IConversationRepository _conversationRepository;
        private readonly IDocumentRepository _documentRepository;
        private readonly IAiChatUserRepository _aiChatUserRepository;
        private readonly IUserService _userService;
        private readonly IEmbeddingService _embeddingService;
        private readonly IAiChatService _responseManager;
        private readonly IUnitOfWork _unitOfWork;

        public Handler(INutritionSummaryService nutritionSummaryService, IConversationRepository conversationRepository,
            IDocumentRepository documentRepository,
            IAiChatUserRepository aiChatUserRepository,
            IUserService userService,
            IEmbeddingService embeddingService,
            IAiChatService responseManager,
            IUnitOfWork unitOfWork)
        {
            _nutritionSummaryService = nutritionSummaryService;
            _conversationRepository = conversationRepository;
            _documentRepository = documentRepository;
            _aiChatUserRepository = aiChatUserRepository;
            _userService = userService;
            _embeddingService = embeddingService;
            _responseManager = responseManager;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<StructuredResponse>> Handle(AnalyzeNutritionCommand request, CancellationToken cancellationToken)
        {
            var aiUser = await _aiChatUserRepository.GetByUserIdAsync(_userService.UserId!, cancellationToken);
            if (aiUser is null)
                return Result<StructuredResponse>.NotFound("AI Chat user not found.");

            var conversation = await _conversationRepository.GetByIdAsync(aiUser.Id, request.ConversationId, cancellationToken);
            if (conversation is null)
                return Result<StructuredResponse>.NotFound("Conversation not found.");

            var userDailyPromptsCount = await _conversationRepository.GetUserDailyConversationPromptsCountAsync(aiUser.Id, cancellationToken);

            if (aiUser.DailyPromptsLimit != -1 &&
                userDailyPromptsCount >= aiUser.DailyPromptsLimit)
            {
                return Result<StructuredResponse>.BadRequest("Daily prompts limit exceeded.");
            }

            var chatMessages = conversation.ChatMessages
                .Where(x => x.Role != AiChatRole.System)
                .OrderBy(x => x.CreatedAt)
                .Where(x => x.CreatedAt >= DateTime.UtcNow.AddDays(-aiUser.ConversationsMessagesHistoryDaysLimit))
                .Select(x => new ChatMessageContent(new AuthorRole(x.Role.ToString()), x.Content))
                .ToList();

            var encoding = GptEncoding.GetEncoding("o200k_base");

            if (encoding.CountTokens(request.Prompt) > aiUser.PromptTokensLimit)
                return Result<StructuredResponse>.BadRequest("Prompt exceeds the token limit.");

            var nutritionSummary = await _nutritionSummaryService.BuildSummaryAsync(aiUser.Id, request.Weeks, cancellationToken);

            var userInputEmbeddings = await _embeddingService.GenerateQueryEmbeddingAsync(request.Prompt, cancellationToken);
            var relevantDocuments = await _documentRepository.GetRelevantDocumentsAsync(userInputEmbeddings.ToArray(), cancellationToken: cancellationToken);

            if (!relevantDocuments.Any())
                return Result<StructuredResponse>.BadRequest("No relevant documents found.");

            var documentsText = string.Join("\n\n",
                relevantDocuments.Select(x => $"Content: {x.Content}"));

            var response = await _responseManager.GenerateStructuredResponseWithNutritionSummaryAsync(
                request.Prompt,
                documentsText,
                nutritionSummary,
                chatMessages,
                aiUser.ResponseTokensLimit,
                cancellationToken
            );
            var responseString = JsonSerializer.Serialize(response);

            var aiChatMessage = AiChatMessage.Create(conversation.Id, AiChatRole.User, request.Prompt, conversation.GetRecentMessage().Id);
            conversation.AddMessage(aiChatMessage);

            var assistantMessage = AiChatMessage.Create(conversation.Id, AiChatRole.Assistant, responseString, aiChatMessage.Id);
            conversation.AddMessage(assistantMessage);

            await _unitOfWork.CommitAsync(cancellationToken);

            return Result.Ok(response with { ConversationId = conversation.Id });
        }
    }
}

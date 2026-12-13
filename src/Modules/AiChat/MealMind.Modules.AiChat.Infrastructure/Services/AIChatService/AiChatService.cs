using System.Text.Json;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Application.Features;
using MealMind.Modules.AiChat.Application.Features.Payloads;
using MealMind.Shared.Abstractions.Extensions;
using MealMind.Shared.Contracts.Dto.AiChat;
using MealMind.Shared.Contracts.Dto.Nutrition;
using Microsoft.AspNetCore.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.Google;
using ChatMessageContent = Microsoft.SemanticKernel.ChatMessageContent;
using TextContent = Microsoft.SemanticKernel.TextContent;

namespace MealMind.Modules.AiChat.Infrastructure.Services.AIChatService;

public class AiChatService : IAiChatService
{
    private readonly IChatCompletionService _chatCompletionService;
    private readonly JsonSerializerOptions _jsonSerializerOptions;
    private const int BaseTokens = 400;

    public AiChatService(IChatCompletionService chatCompletionService)
    {
        _chatCompletionService = chatCompletionService;
        _jsonSerializerOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };
    }

    //mayby make it T GenerateStructuredResponseAsync<T>
    public async Task<StructuredResponse> GenerateStructuredResponseAsync(string userPrompt, string documentsText,
        List<ChatMessageContent> chatMessages, int responseTokensLimit,
        CancellationToken cancellationToken = default)
    {
        var systemPrompt = PromptTemplate.ConversationPrompt(userPrompt, documentsText, responseTokensLimit);

        var systemMessage = new ChatMessageContent(AuthorRole.System, systemPrompt);
        chatMessages.Add(systemMessage);

        var userMessage = new ChatMessageContent(AuthorRole.User, userPrompt);
        chatMessages.Add(userMessage);

        var chatHistory = new ChatHistory(chatMessages);

        var response = await _chatCompletionService.GetChatMessageContentsAsync(chatHistory, new GeminiPromptExecutionSettings
        {
            MaxTokens = BaseTokens + responseTokensLimit,
            ResponseMimeType = "application/json"
        }, cancellationToken: cancellationToken);

        return ParseResponse<StructuredResponse>(response);
    }

    public async Task<StructuredResponse> GenerateStructuredResponseWithNutritionSummaryAsync(
        string userPrompt,
        string documentsText,
        string nutritionSummary,
        List<ChatMessageContent> chatMessages,
        int responseTokensLimit, CancellationToken cancellationToken = default)
    {
        var systemPrompt = PromptTemplate.ConversationPromptWithNutritionSummary(userPrompt, documentsText, nutritionSummary, responseTokensLimit);

        var systemMessage = new ChatMessageContent(AuthorRole.System, systemPrompt);
        chatMessages.Add(systemMessage);

        var userMessage = new ChatMessageContent(AuthorRole.User, userPrompt);
        chatMessages.Add(userMessage);

        var chatHistory = new ChatHistory(chatMessages);

        var response = await _chatCompletionService.GetChatMessageContentsAsync(chatHistory, new GeminiPromptExecutionSettings
        {
            MaxTokens = BaseTokens + responseTokensLimit,
            ResponseMimeType = "application/json"
        }, cancellationToken: cancellationToken);

        return ParseResponse<StructuredResponse>(response);
    }

    public async Task<AnalyzedImageStructuredResponse> AnalyzeImageWithPromptAsync(
        string? userPrompt,
        IFormFile imageFile,
        CancellationToken cancellationToken = default)
    {
        var imageBytes = await imageFile.ToReadOnlyMemoryByteArrayAsync(cancellationToken);

        var systemMessage = new ChatMessageContent(AuthorRole.System, PromptTemplate.ImageAnalysisPrompt(userPrompt ?? string.Empty));

        var chatHistory = new ChatHistory();

        var complexUserMessage = new ChatMessageContent(AuthorRole.User, [
            new TextContent(userPrompt ?? string.Empty),
            CreateImageContent(imageBytes)
        ]);

        chatHistory.AddRange([systemMessage, complexUserMessage]);

        var response = await _chatCompletionService.GetChatMessageContentsAsync(chatHistory, new GeminiPromptExecutionSettings
        {
            MaxTokens = 2000,
            ResponseMimeType = "application/json"
        }, cancellationToken: cancellationToken);

        var structuredResponse = ParseResponse<AnalyzedImageStructuredResponse>(response);
        var structuredResponseWithImage = structuredResponse with { ImageBytes = imageBytes.ToArray() };

        return structuredResponseWithImage;
    }

    public async Task<FoodDto> CreateFoodFromPromptAsync(string userPrompt, IFormFile? imageFile, CancellationToken cancellationToken = default)
    {
        var systemMessage = new ChatMessageContent(AuthorRole.System, PromptTemplate.FoodCreationPrompt(userPrompt));

        var userContent = new ChatMessageContentItemCollection { new TextContent(userPrompt) };
        if (imageFile is { Length: > 0 })
        {
            var imageBytes = await imageFile.ToReadOnlyMemoryByteArrayAsync(cancellationToken);
            userContent.Add(CreateImageContent(imageBytes));
        }

        var complexUserMessage = new ChatMessageContent(AuthorRole.User, userContent);

        var chatHistory = new ChatHistory([systemMessage, complexUserMessage]);

        var response = await _chatCompletionService.GetChatMessageContentsAsync(chatHistory, new GeminiPromptExecutionSettings
        {
            MaxTokens = 1000,
            ResponseMimeType = "application/json"
        }, cancellationToken: cancellationToken);

        var foodDto = ParseResponse<FoodDto>(response);

        var n = foodDto.NutritionPer100G;
        var computedCalories = Math.Round((n.Protein * 4m) + (n.Carbohydrates * 4m) + (n.Fat * 9m), 1);

        return foodDto with
        {
            NutritionPer100G = n with { Calories = computedCalories }
        };
    }

    public async Task<FoodTagsResult> GenerateFoodTagsAsync(string foodName, string? brand, CancellationToken cancellationToken = default)
    {
        var systemMessage = new ChatMessageContent(AuthorRole.User, PromptTemplate.FoodTagsPrompt(foodName, brand));

        var chatHistory = new ChatHistory([systemMessage]);

        var response = await _chatCompletionService.GetChatMessageContentsAsync(chatHistory, new GeminiPromptExecutionSettings
        {
            MaxTokens = 700,
            ResponseMimeType = "application/json"
        }, cancellationToken: cancellationToken);

        return ParseResponse<FoodTagsResult>(response);
    }

    private static ImageContent CreateImageContent(ReadOnlyMemory<byte> bytes)
        => new(bytes, ImageUpload.DetectMimeType(bytes.Span)
                      ?? throw new ArgumentException("Image must be a JPEG or PNG.", nameof(bytes)));

    // One reserved call = one Gemini request: an unreadable answer is an error for the caller, not a reason for another paid call.
    private T ParseResponse<T>(IReadOnlyList<ChatMessageContent> response)
    {
        var responseText = response.FirstOrDefault()?.Content;

        if (string.IsNullOrWhiteSpace(responseText))
            throw new JsonException("The AI model returned an empty response.");

        return JsonSerializer.Deserialize<T>(responseText, _jsonSerializerOptions)
               ?? throw new JsonException("The AI model returned an empty JSON document.");
    }
}

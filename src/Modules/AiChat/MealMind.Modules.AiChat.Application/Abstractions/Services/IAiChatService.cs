using MealMind.Modules.AiChat.Application.Features.Payloads;
using MealMind.Shared.Contracts.Dto.AiChat;
using MealMind.Shared.Contracts.Dto.Nutrition;
using Microsoft.AspNetCore.Http;
using Microsoft.SemanticKernel;

namespace MealMind.Modules.AiChat.Application.Abstractions.Services;

public interface IAiChatService
{
    Task<StructuredResponse> GenerateStructuredResponseAsync(
        string userPrompt,
        string? documentsText,
        List<ChatMessageContent> chatMessages,
        int responseTokensLimit,
        CancellationToken cancellationToken = default);

    Task<StructuredResponse> GenerateStructuredResponseWithNutritionSummaryAsync(
        string userPrompt,
        string? documentsText,
        string nutritionSummary,
        List<ChatMessageContent> chatMessages,
        int responseTokensLimit,
        CancellationToken cancellationToken = default);

    Task<AnalyzedImageStructuredResponse> AnalyzeImageWithPromptAsync(
        string? userPrompt,
        IFormFile imageFile,
        CancellationToken cancellationToken = default);

    Task<FoodDto> CreateFoodFromPromptAsync(
        string userPrompt,
        IFormFile? imageFile,
        CancellationToken cancellationToken = default);

    Task<FoodTagsResult> GenerateFoodTagsAsync(
        string foodName,
        string? brand,
        CancellationToken cancellationToken = default);
}

using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Shared.Abstractions.QueriesAndCommands.Queries;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.AiChat;
using MealMind.Shared.Contracts.Result;
using Microsoft.Extensions.Logging;

namespace MealMind.Modules.AiChat.Application.Features.Queries.GenerateFoodTagsQuery;

public class GenerateFoodTagsQueryHandler : IQueryHandler<Shared.Abstractions.Messaging.AiChat.GenerateFoodTagsQuery, FoodTagsResult>
{
    private readonly IAiChatService _aiChatService;
    private readonly IUserService _userService;
    private readonly IAiChatUserRepository _aiChatUserRepository;
    private readonly IAiUsageLimiter _aiUsageLimiter;
    private readonly ILogger<GenerateFoodTagsQueryHandler> _logger;

    public GenerateFoodTagsQueryHandler(IAiChatService aiChatService, IUserService userService,
        IAiChatUserRepository aiChatUserRepository, IAiUsageLimiter aiUsageLimiter, ILogger<GenerateFoodTagsQueryHandler> logger)
    {
        _aiChatService = aiChatService;
        _userService = userService;
        _aiChatUserRepository = aiChatUserRepository;
        _aiUsageLimiter = aiUsageLimiter;
        _logger = logger;
    }

    public async Task<Result<FoodTagsResult>> Handle(Shared.Abstractions.Messaging.AiChat.GenerateFoodTagsQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = _userService.UserId;
        if (userId is null)
            return Result<FoodTagsResult>.Unauthorized("User is not authenticated.");

        var user = await _aiChatUserRepository.GetByUserIdAsync(userId, cancellationToken);
        if (user is null)
            return Result<FoodTagsResult>.NotFound("AI Chat user not found.");

        try
        {
            var aiResult = await _aiUsageLimiter.ExecuteAsync(user.Id, user.Tier, AiUsageKind.FoodTags,
                () => _aiChatService.GenerateFoodTagsAsync(query.ProductName, query.Brand, cancellationToken), cancellationToken);

            if (!aiResult.IsSuccess)
                return aiResult;

            var response = aiResult.Value!;

            if (response.Categories.Count == 0 && response.DietaryTags.Count == 0)
                return Result<FoodTagsResult>.NotFound("No tags found for the given food item.");

            return aiResult;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "Food tag generation failed for {FoodName}.", query.ProductName);
            return Result<FoodTagsResult>.BadRequest("Automatic tagging is currently unavailable.");
        }
    }
}
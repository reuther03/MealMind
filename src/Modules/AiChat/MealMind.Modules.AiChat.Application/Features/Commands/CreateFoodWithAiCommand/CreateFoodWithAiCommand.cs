using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Shared.Abstractions.QueriesAndCommands.Commands;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.Nutrition;
using MealMind.Shared.Contracts.Result;
using MealMind.Shared.Events.AiChat;
using Microsoft.AspNetCore.Http;

namespace MealMind.Modules.AiChat.Application.Features.Commands.CreateFoodWithAiCommand;

public record CreateFoodWithAiCommand(string FoodPrompt, IFormFile? ImageFile) : ICommand<Guid>
{
    public sealed class Handler : ICommandHandler<CreateFoodWithAiCommand, Guid>
    {
        private readonly IAiChatUserRepository _userRepository;
        private readonly IAiChatService _aiChatService;
        private readonly IAiUsageLimiter _aiUsageLimiter;
        private readonly IUserService _userService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IOutboxService _outboxService;

        public Handler(IAiChatUserRepository userRepository, IAiChatService aiChatService, IUserService userService, IUnitOfWork unitOfWork,
            IOutboxService outboxService, IAiUsageLimiter aiUsageLimiter)
        {
            _userRepository = userRepository;
            _aiChatService = aiChatService;
            _aiUsageLimiter = aiUsageLimiter;
            _userService = userService;
            _unitOfWork = unitOfWork;
            _outboxService = outboxService;
        }

        public async Task<Result<Guid>> Handle(CreateFoodWithAiCommand command, CancellationToken cancellationToken)
        {
            if (_userService.UserId is null)
                return Result<Guid>.Unauthorized("User is not authenticated.");

            var user = await _userRepository.GetByUserIdAsync(_userService.UserId, cancellationToken);
            if (user is null)
                return Result<Guid>.NotFound("AI Chat user not found.");

            if (string.IsNullOrWhiteSpace(command.FoodPrompt))
                return Result<Guid>.BadRequest("A food description is required.");

            if (AiTokenCounter.Count(command.FoodPrompt) > user.PromptTokensLimit)
                return Result<Guid>.BadRequest(AiTokenCounter.PromptLimitMessage);

            if (command.ImageFile is { Length: > 0 } image)
            {
                var imageError = await ImageUpload.GetValidationErrorAsync(image, cancellationToken);
                if (imageError is not null)
                    return Result<Guid>.BadRequest(imageError);
            }

            var aiResult = await _aiUsageLimiter.ExecuteAsync(user.Id, user.Tier, AiUsageKind.FoodCreation,
                () => _aiChatService.CreateFoodFromPromptAsync(command.FoodPrompt, command.ImageFile, cancellationToken), cancellationToken);

            if (!aiResult.IsSuccess)
                return new Result<Guid> { StatusCode = aiResult.StatusCode, Message = aiResult.Message };

            var response = aiResult.Value!;

            // Generated here so the client gets the id right away (the Nutrition module creates the food from the outbox later).
            var foodId = Guid.NewGuid();

            await _outboxService.SaveAsync(
                new FoodCreatedEvent(
                    new FoodDto
                    {
                        Id = foodId,
                        Name = response.Name,
                        Brand = response.Brand,
                        Categories = response.Categories?.Select(x => x).ToList(),
                        DietaryTags = response.DietaryTags?.Select(x => x).ToList(),
                        NutritionPer100G = new NutrimentsPer100GDto
                        {
                            Calories = response.NutritionPer100G.Calories,
                            Protein = response.NutritionPer100G.Protein,
                            Carbohydrates = response.NutritionPer100G.Carbohydrates,
                            Fat = response.NutritionPer100G.Fat,
                            Fiber = response.NutritionPer100G.Fiber,
                            Sugar = response.NutritionPer100G.Sugar,
                            SaturatedFat = response.NutritionPer100G.SaturatedFat,
                            Sodium = response.NutritionPer100G.Sodium,
                            Salt = response.NutritionPer100G.Salt,
                            Cholesterol = response.NutritionPer100G.Cholesterol
                        },
                        CreatedAt = DateTime.UtcNow,
                        FoodSource = FoodDataSource.User,
                        // Same rule as a custom food: private foods belong to their author and only they can find them.
                        IsPrivate = true,
                        CreatedBy = user.Id.Value
                    }
                ), cancellationToken);

            await _unitOfWork.CommitAsync(cancellationToken);

            return Result<Guid>.Ok(foodId);
        }
    }
}

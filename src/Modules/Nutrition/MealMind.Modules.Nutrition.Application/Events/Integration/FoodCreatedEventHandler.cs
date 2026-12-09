using MealMind.Modules.Nutrition.Application.Abstractions;
using MealMind.Modules.Nutrition.Application.Abstractions.Database;
using MealMind.Modules.Nutrition.Domain.Food;
using MealMind.Shared.Abstractions.Events.Core;
using MealMind.Shared.Events.AiChat;
using Microsoft.Extensions.Logging;

namespace MealMind.Modules.Nutrition.Application.Events.Integration;

public class FoodCreatedEventHandler : IEventHandler<FoodCreatedEvent>
{
    private readonly IFoodRepository _foodRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<FoodCreatedEventHandler> _logger;

    public FoodCreatedEventHandler(IFoodRepository foodRepository, IUnitOfWork unitOfWork, ILogger<FoodCreatedEventHandler> logger)
    {
        _foodRepository = foodRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task Handle(FoodCreatedEvent notification, CancellationToken cancellationToken)
    {
        // A retried outbox event must not insert the same id twice.
        if (notification.Food is { Id: { } existingId, CreatedBy: { } ownerId } &&
            await _foodRepository.GetByIdAsync(FoodId.From(existingId), ownerId, cancellationToken) is not null)
        {
            _logger.LogInformation("Food {FoodId} already exists, skipping duplicate FoodCreatedEvent.", existingId);
            return;
        }

        var nutritionPer100G = new NutritionPer100G(
            notification.Food.NutritionPer100G.Calories,
            notification.Food.NutritionPer100G.Protein,
            notification.Food.NutritionPer100G.Carbohydrates,
            notification.Food.NutritionPer100G.Fat,
            notification.Food.NutritionPer100G.Salt,
            notification.Food.NutritionPer100G.Sugar,
            notification.Food.NutritionPer100G.SaturatedFat,
            notification.Food.NutritionPer100G.Fiber,
            notification.Food.NutritionPer100G.Sodium,
            notification.Food.NutritionPer100G.Cholesterol
        );

        var food = Food.Create(
            notification.Food.Name,
            nutritionPer100G,
            notification.Food.FoodSource,
            notification.Food.IsPrivate,
            notification.Food.CreatedBy,
            notification.Food.Barcode,
            notification.Food.ImageUrl,
            notification.Food.Brand,
            // AiChat generates the id up front so it can return it to the client before the event is processed.
            notification.Food.Id.HasValue ? FoodId.From(notification.Food.Id.Value) : null
        );

        // The AI returns tag names; anything outside the enums is skipped instead of failing the whole food.
        var categories = ParseEnums<Category>(notification.Food.Categories);
        var dietaryTags = ParseEnums<DietaryTag>(notification.Food.DietaryTags);
        food.AssignTags(categories, dietaryTags);

        await _foodRepository.AddAsync(food, cancellationToken);

        // Throwing marks the outbox event as Failed, so it is retried.
        var commit = await _unitOfWork.CommitAsync(cancellationToken);
        if (!commit.IsSuccess)
            throw new InvalidOperationException($"Failed to save food {notification.Food.Name}.");

        _logger.LogInformation("Food created: {FoodName} (ID: {FoodId})", food.Name, food.Id);
    }

    private static List<TEnum> ParseEnums<TEnum>(IEnumerable<string>? values) where TEnum : struct, Enum
        => (values ?? [])
            .Select(v => Enum.TryParse<TEnum>(v, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) ? parsed : (TEnum?)null)
            .Where(v => v is not null)
            .Select(v => v!.Value)
            .Distinct()
            .ToList();
}
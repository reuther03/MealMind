using MealMind.Modules.Nutrition.Application.Abstractions;
using MealMind.Modules.Nutrition.Application.Abstractions.Database;
using MealMind.Modules.Nutrition.Domain.Food;
using MealMind.Modules.Nutrition.Domain.Tracking;
using MealMind.Shared.Abstractions.Events.Core;
using MealMind.Shared.Events.AiChat;
using Microsoft.Extensions.Logging;

namespace MealMind.Modules.Nutrition.Application.Events.Integration;

public class ImageAnalyzeCreatedEventHandler : IEventHandler<ImageAnalyzeCreatedEvent>
{
    private readonly IDailyLogRepository _dailyLogRepository;
    private readonly IUserProfileRepository _userProfileRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<ImageAnalyzeCreatedEventHandler> _logger;

    public ImageAnalyzeCreatedEventHandler(IDailyLogRepository dailyLogRepository, IUserProfileRepository userProfileRepository, IUnitOfWork unitOfWork,
        ILogger<ImageAnalyzeCreatedEventHandler> logger)
    {
        _dailyLogRepository = dailyLogRepository;
        _userProfileRepository = userProfileRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task Handle(ImageAnalyzeCreatedEvent notification, CancellationToken cancellationToken)
    {
        var dailyLog = await _dailyLogRepository.GetByDateAsync(notification.DailyLogDate, notification.UserId, cancellationToken);
        if (dailyLog == null)
        {
            // The user picked a day without a log (e.g. outside the pre-created range) - create it instead of dropping the entry.
            var userProfile = await _userProfileRepository.GetWithIncludesByIdAsync(notification.UserId, cancellationToken);
            if (userProfile == null)
            {
                _logger.LogWarning("User profile {UserId} not found. Cannot add food entry from image analyze.", notification.UserId);
                return;
            }

            var caloriesGoal = userProfile.GetCaloriesGoalFor(notification.DailyLogDate.DayOfWeek) ?? 2000;
            dailyLog = DailyLog.CreateWithMeals(notification.DailyLogDate, caloriesGoal, userProfile.Id);
            await _dailyLogRepository.AddAsync(dailyLog, cancellationToken);
        }

        var foodEntry = FoodEntry.CreateFromImageAnalyze(
            notification.FoodName,
            notification.QuantityInGrams,
            notification.TotalCalories,
            notification.TotalProteins,
            notification.TotalCarbohydrates,
            notification.TotalFats
        );

        var meal = dailyLog.Meals.FirstOrDefault(m => m.MealType == (MealType)notification.MealType);
        if (meal == null)
        {
            _logger.LogWarning("Meal of type {MealType} not found in daily log for user {UserId} on date {Date}. Food entry from image analyze dropped.",
                notification.MealType, notification.UserId, notification.DailyLogDate);
            return;
        }

        meal.AddFood(foodEntry);

        // Throwing marks the outbox event as Failed, so it is retried instead of being lost as "processed".
        var commit = await _unitOfWork.CommitAsync(cancellationToken);
        if (!commit.IsSuccess)
            throw new InvalidOperationException(
                $"Failed to save the food entry from image analyze for user {notification.UserId.Value} on {notification.DailyLogDate}.");

        _logger.LogInformation("Added food entry from image analyze to daily log for user {UserId} on date {Date}. Food: {FoodName}, Quantity: {Quantity}g",
            notification.UserId, notification.DailyLogDate, notification.FoodName, notification.QuantityInGrams);
    }
}

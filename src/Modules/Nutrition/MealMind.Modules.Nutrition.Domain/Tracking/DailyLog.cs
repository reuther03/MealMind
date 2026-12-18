using MealMind.Modules.Nutrition.Domain.Food;
using MealMind.Shared.Abstractions.Exception;
using MealMind.Shared.Abstractions.Kernel.Primitives;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;

namespace MealMind.Modules.Nutrition.Domain.Tracking;

public class DailyLog : AggregateRoot<DailyLogId>
{
    private readonly List<Meal> _meals = [];

    public DateOnly CurrentDate { get; private set; }
    public decimal? CurrentWeight { get; private set; }
    public IReadOnlyList<Meal> Meals => _meals.AsReadOnly();
    public decimal CaloriesGoal { get; private set; }
    public decimal TotalCalories => _meals.Sum(m => m.TotalCalories);
    public decimal TotalProteins => _meals.Sum(m => m.TotalProteins);
    public decimal TotalCarbohydrates => _meals.Sum(m => m.TotalCarbohydrates);
    public decimal? TotalSugars => _meals.Sum(m => m.TotalSugars);
    public decimal TotalFats => _meals.Sum(m => m.TotalFats);
    public decimal? TotalSaturatedFats => _meals.Sum(m => m.TotalSaturatedFats);
    public decimal? TotalFiber => _meals.Sum(m => m.TotalFiber);
    public decimal? TotalSodium => _meals.Sum(m => m.TotalSodium);
    public UserId UserId { get; private set; }


    private DailyLog()
    {
    }

    private DailyLog(DailyLogId id, DateOnly currentDate, decimal? currentWeight, decimal caloriesGoal, UserId userId) : base(id)
    {
        CurrentDate = currentDate;
        CurrentWeight = currentWeight; // null = not weighed that day
        CaloriesGoal = caloriesGoal;
        UserId = userId;
    }

    public static DailyLog Create(DateOnly currentDate, decimal? currentWeight, decimal caloriesGoal, UserId userId) =>
        new(DailyLogId.New(), currentDate, currentWeight, caloriesGoal, userId);

    /// <summary>A day ready for logging: one empty meal per <see cref="MealType"/>.</summary>
    public static DailyLog CreateWithMeals(DateOnly currentDate, decimal caloriesGoal, UserId userId)
    {
        var dailyLog = Create(currentDate, null, caloriesGoal, userId);

        foreach (var mealType in Enum.GetValues<MealType>())
            dailyLog.AddMeal(Meal.Initialize(mealType, userId));

        return dailyLog;
    }

    public void UpdateCaloriesGoal(decimal caloriesGoal)
        => CaloriesGoal = caloriesGoal <= 0
            ? throw new DomainException("Calories goal must be greater than zero.")
            : caloriesGoal;

    public void AddMeal(Meal meal)
    {
        if (_meals.Any(m => m.MealType == meal.MealType))
            throw new DomainException($"Meal of type {meal.MealType} already exists for this day.");

        _meals.Add(meal);
    }

    public void RemoveFoodEntry(Guid foodEntryId)
        => GetMealWithEntry(foodEntryId).RemoveFood(foodEntryId);

    /// <summary>Changes the portion of an entry and optionally moves it to another meal of the same day.</summary>
    public void UpdateFoodEntry(Guid foodEntryId, decimal quantityInGrams, MealType mealType)
    {
        var sourceMeal = GetMealWithEntry(foodEntryId);
        var foodEntry = sourceMeal.Foods.First(f => f.Id == foodEntryId);

        if (sourceMeal.MealType == mealType)
        {
            foodEntry.ChangeQuantity(quantityInGrams);
            return;
        }

        var targetMeal = _meals.FirstOrDefault(m => m.MealType == mealType)
                         ?? throw new DomainException($"Meal of type {mealType} not found for this day.");

        // Moved as a copy: re-parenting the same tracked entity between required relationships is fragile in EF.
        var movedEntry = foodEntry.Copy();
        movedEntry.ChangeQuantity(quantityInGrams);

        sourceMeal.RemoveFood(foodEntryId);
        targetMeal.AddFood(movedEntry);
    }

    private Meal GetMealWithEntry(Guid foodEntryId)
        => _meals.FirstOrDefault(m => m.Foods.Any(f => f.Id == foodEntryId))
           ?? throw new DomainException("Food entry not found in this daily log.");

    // Same range as PersonalData.Weight.
    public void UpdateCurrentWeight(decimal currentWeight)
        => CurrentWeight = currentWeight is < 10 or > 400
            ? throw new DomainException("Weight must be between 10 and 400 kg.")
            : currentWeight;
}
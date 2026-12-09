using MealMind.Modules.Nutrition.Domain.Food;
using MealMind.Modules.Nutrition.Domain.Tracking;
using MealMind.Shared.Abstractions.Exception;
using MealMind.Shared.Abstractions.Kernel.Primitives;
using MealMind.Shared.Abstractions.Kernel.ValueObjects;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;

namespace MealMind.Modules.Nutrition.Domain.UserProfile;

public class UserProfile : AggregateRoot<UserId>
{
    private readonly List<NutritionTarget> _nutritionTargets = [];
    private readonly List<FoodId> _favoriteFoods = [];
    private readonly List<MealId> _favoriteMeals = [];
    public Name Username { get; private set; }
    public Email Email { get; private set; }
    public PersonalData PersonalData { get; private set; }
    public SubscriptionTier SubscriptionTier { get; private set; }
    public IReadOnlyList<NutritionTarget> NutritionTargets => _nutritionTargets.AsReadOnly();
    public IReadOnlyList<FoodId> FavoriteFoods => _favoriteFoods.AsReadOnly();
    public IReadOnlyList<MealId> FavoriteMeals => _favoriteMeals.AsReadOnly();


    private UserProfile()
    {
    }

    private UserProfile(UserId id, Name userName, Email email, SubscriptionTier subscriptionTier) : base(id)
    {
        Username = userName;
        Email = email;
        SubscriptionTier = subscriptionTier;
    }

    public static UserProfile Create(UserId id, Name userName, Email email, SubscriptionTier subscriptionTier)
        => new(id, userName, email, subscriptionTier);

    public void SetPersonalData(PersonalData personalData)
        => PersonalData = personalData;

    public void AddNutritionTarget(NutritionTarget nutritionTarget)
    {
        if (_nutritionTargets.Any(x => x.ActiveDays.Any(z => nutritionTarget.ActiveDays.Select(c => c.DayOfWeek).Contains(z.DayOfWeek))))
            throw new DomainException("A nutrition target with overlapping active days already exists.");

        _nutritionTargets.Add(nutritionTarget);
    }

    public void UpdateNutritionTargetDays(Guid nutritionTargetId, List<DayOfWeek> newDays)
    {
        var nutritionTarget = _nutritionTargets.FirstOrDefault(x => x.Id == nutritionTargetId)
                              ?? throw new DomainException("Nutrition target not found.");

        var takenDays = _nutritionTargets
            .Where(x => x.Id != nutritionTargetId)
            .SelectMany(x => x.ActiveDays)
            .Select(x => x.DayOfWeek)
            .Intersect(newDays)
            .ToList();

        if (takenDays.Count > 0)
            throw new DomainException($"Already used by another nutrition target: {string.Join(", ", takenDays)}.");

        nutritionTarget.UpdateActiveDays(newDays);
    }

    public void AddFavoriteFood(FoodId foodId)
    {
        if (_favoriteFoods.Contains(foodId))
            throw new DomainException("Food is already in favorites.");

        _favoriteFoods.Add(foodId);
    }

    public void RemoveFavoriteFood(FoodId foodId)
    {
        if (!_favoriteFoods.Remove(foodId))
            throw new DomainException("Food is not in favorites.");
    }

    public decimal? GetCaloriesGoalFor(DayOfWeek dayOfWeek)
        => _nutritionTargets
            .FirstOrDefault(t => t.ActiveDays.Any(d => d.DayOfWeek == dayOfWeek))
            ?.Calories;

    public void AddFavoriteMeal(Guid mealId)
    {
        if (_favoriteMeals.Contains(mealId))
            throw new InvalidOperationException("Meal is already in favorites.");

        _favoriteMeals.Add(mealId);
    }

    public void UpdateSubscriptionTier(SubscriptionTier subscriptionTier)
        => SubscriptionTier = subscriptionTier;
}

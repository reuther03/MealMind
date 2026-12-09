using MealMind.Modules.Nutrition.Domain.Food;
using MealMind.Shared.Abstractions.Exception;
using MealMind.Shared.Abstractions.Kernel.Primitives;
using MealMind.Shared.Abstractions.Kernel.ValueObjects;

namespace MealMind.Modules.Nutrition.Domain.Tracking;

public class FoodEntry : Entity<Guid>
{
    public FoodId? FoodId { get; private set; }
    public Name FoodName { get; private set; }
    public Name? FoodBrand { get; private set; }
    public decimal QuantityInGrams { get; private set; }
    public decimal TotalCalories { get; private set; }
    public decimal TotalProteins { get; private set; }
    public decimal TotalCarbohydrates { get; private set; }
    public decimal TotalFats { get; private set; }
    public decimal? TotalSugars { get; private set; }
    public decimal? TotalSaturatedFats { get; private set; }
    public decimal? TotalFiber { get; private set; }
    public decimal? TotalSodium { get; private set; }
    public decimal? TotalSalt { get; private set; }
    public decimal? TotalCholesterol { get; private set; }
    public FoodEntrySource Source { get; private set; }

    private FoodEntry()
    {
    }

    private FoodEntry(Guid id, FoodId foodId, Name foodName, Name? foodBrand, decimal quantityInGrams, decimal totalCalories, decimal totalProteins,
        decimal totalCarbohydrates, decimal totalFats, decimal? totalSugars, decimal? totalSaturatedFats, decimal? totalFiber, decimal? totalSodium,
        decimal? totalSalt, decimal? totalCholesterol) : base(id)
    {
        FoodId = foodId;
        FoodName = foodName;
        FoodBrand = foodBrand;
        QuantityInGrams = quantityInGrams;
        TotalCalories = totalCalories;
        TotalProteins = totalProteins;
        TotalCarbohydrates = totalCarbohydrates;
        TotalFats = totalFats;
        TotalSugars = totalSugars;
        TotalSaturatedFats = totalSaturatedFats;
        TotalFiber = totalFiber;
        TotalSodium = totalSodium;
        TotalSalt = totalSalt;
        TotalCholesterol = totalCholesterol;
    }

    private FoodEntry(Guid id, FoodId? foodId, Name foodName, Name? foodBrand, decimal quantityInGrams, decimal totalCalories, decimal totalProteins,
        decimal totalCarbohydrates, decimal totalFats, decimal? totalSugars, decimal? totalSaturatedFats, decimal? totalFiber, decimal? totalSodium,
        decimal? totalSalt, decimal? totalCholesterol, FoodEntrySource source) : base(id)
    {
        FoodId = foodId;
        FoodName = foodName;
        FoodBrand = foodBrand;
        QuantityInGrams = quantityInGrams;
        TotalCalories = totalCalories;
        TotalProteins = totalProteins;
        TotalCarbohydrates = totalCarbohydrates;
        TotalSugars = totalSugars;
        TotalFats = totalFats;
        TotalSaturatedFats = totalSaturatedFats;
        TotalFiber = totalFiber;
        TotalSodium = totalSodium;
        TotalSalt = totalSalt;
        TotalCholesterol = totalCholesterol;
        Source = source;
    }

    public static FoodEntry Create(Food.Food food, decimal quantityInGrams)
    {
        if (quantityInGrams <= 0)
            throw new DomainException("Quantity must be greater than zero");

        var factor = quantityInGrams / 100m;

        return new FoodEntry(
            Guid.NewGuid(),
            food.Id,
            food.Name,
            food.Brand != null ? new Name(food.Brand) : null,
            quantityInGrams,
            Math.Round(food.NutritionPer100G.Calories * factor, 2),
            Math.Round(food.NutritionPer100G.Protein * factor, 2),
            Math.Round(food.NutritionPer100G.Carbohydrates * factor, 2),
            Math.Round(food.NutritionPer100G.Fat * factor, 2),
            food.NutritionPer100G.Sugar.HasValue ? Math.Round(food.NutritionPer100G.Sugar.Value * factor, 2) : null,
            food.NutritionPer100G.SaturatedFat.HasValue ? Math.Round(food.NutritionPer100G.SaturatedFat.Value * factor, 2) : null,
            food.NutritionPer100G.Fiber.HasValue ? Math.Round(food.NutritionPer100G.Fiber.Value * factor, 2) : null,
            food.NutritionPer100G.Sodium.HasValue ? Math.Round(food.NutritionPer100G.Sodium.Value * factor, 2) : null,
            food.NutritionPer100G.Salt.HasValue ? Math.Round(food.NutritionPer100G.Salt.Value * factor, 2) : null,
            food.NutritionPer100G.Cholesterol.HasValue ? Math.Round(food.NutritionPer100G.Cholesterol.Value * factor, 2) : null,
            FoodEntrySource.Database
        );
    }

    /// <summary>Changes the portion size; all nutrient totals are rescaled proportionally.</summary>
    public void ChangeQuantity(decimal quantityInGrams)
    {
        if (quantityInGrams <= 0)
            throw new DomainException("Quantity must be greater than zero");

        var factor = quantityInGrams / QuantityInGrams;

        QuantityInGrams = quantityInGrams;
        TotalCalories = Math.Round(TotalCalories * factor, 2);
        TotalProteins = Math.Round(TotalProteins * factor, 2);
        TotalCarbohydrates = Math.Round(TotalCarbohydrates * factor, 2);
        TotalFats = Math.Round(TotalFats * factor, 2);
        TotalSugars = TotalSugars.HasValue ? Math.Round(TotalSugars.Value * factor, 2) : null;
        TotalSaturatedFats = TotalSaturatedFats.HasValue ? Math.Round(TotalSaturatedFats.Value * factor, 2) : null;
        TotalFiber = TotalFiber.HasValue ? Math.Round(TotalFiber.Value * factor, 2) : null;
        TotalSodium = TotalSodium.HasValue ? Math.Round(TotalSodium.Value * factor, 2) : null;
        TotalSalt = TotalSalt.HasValue ? Math.Round(TotalSalt.Value * factor, 2) : null;
        TotalCholesterol = TotalCholesterol.HasValue ? Math.Round(TotalCholesterol.Value * factor, 2) : null;
    }

    /// <summary>Same food and values under a new id - used when moving an entry to another meal.</summary>
    public FoodEntry Copy()
        => new(Guid.NewGuid(), FoodId, FoodName, FoodBrand, QuantityInGrams, TotalCalories, TotalProteins,
            TotalCarbohydrates, TotalFats, TotalSugars, TotalSaturatedFats, TotalFiber, TotalSodium, TotalSalt,
            TotalCholesterol, Source);

    public static FoodEntry CreateFromImageAnalyze(Name foodName, decimal quantityInGrams, decimal totalCalories, decimal totalProteins,
        decimal totalCarbohydrates, decimal totalFats)
    {
        if (quantityInGrams <= 0)
            throw new DomainException("Quantity must be greater than zero");

        return new FoodEntry(
            Guid.NewGuid(),
            null,
            foodName,
            null,
            quantityInGrams,
            totalCalories,
            totalProteins,
            totalCarbohydrates,
            totalFats,
            null,
            null,
            null,
            null,
            null,
            null,
            FoodEntrySource.ImageAnalysis
        );
    }
}
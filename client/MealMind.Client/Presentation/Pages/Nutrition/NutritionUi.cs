namespace MealMind.Client.Presentation.Pages.Nutrition;

/// <summary>Shared helpers for the Nutrition pages.</summary>
public static class NutritionUi
{
    // Backend enum MealType: Breakfast = 0, Lunch = 1, Dinner = 2, Snack = 3, Other = 4.
    public static readonly (int Value, string Name)[] MealTypes =
        [(0, "Breakfast"), (1, "Lunch"), (2, "Dinner"), (3, "Snack"), (4, "Other")];

    public static string MealName(int mealType)
        => MealTypes.FirstOrDefault(m => m.Value == mealType) is { Name: not null } meal ? meal.Name : "Meal";

    public static bool IsMealType(int mealType) => MealTypes.Any(m => m.Value == mealType);

    // Backend enum Category, in declaration order - values start at 1 (Meat = 1, Poultry = 2, ...).
    private static readonly string[] CategoryNames =
    [
        "Meat", "Poultry", "Fish", "Seafood", "Dairy", "Yogurt", "Cheese", "Eggs", "Plant protein",
        "Grains", "Bread", "Pasta", "Rice", "Cereals", "Legumes", "Potatoes", "Sweet potatoes",
        "Vegetables", "Leafy greens", "Fruits", "Berries", "Nuts", "Seeds",
        "Oils", "Butters", "Avocados",
        "Water", "Coffee", "Tea", "Juice", "Soda", "Alcohol",
        "Chocolate", "Candy", "Biscuits", "Chips", "Ice cream",
        "Soup", "Salad", "Fast food", "Frozen meal", "Restaurant meal",
        "Protein powder", "Creatine", "Vitamins",
        "Condiments", "Sauces", "Spices", "Other"
    ];

    public static readonly (int Value, string Name)[] Categories =
        CategoryNames.Select((name, i) => (i + 1, name)).ToArray();

    /// <summary>Same rule as the backend NutritionPer100G: kcal must be within ±30% of 4/4/9 from macros.</summary>
    public static bool CaloriesMatchMacros(decimal calories, decimal protein, decimal carbohydrates, decimal fat)
    {
        var calculated = protein * 4 + carbohydrates * 4 + fat * 9;
        return calculated >= calories * 0.7m && calculated <= calories * 1.3m;
    }

    /// <summary>Same rule as NutritionTarget.CreateFromGrams/UpdateForGrams: macros within ±12 kcal of the goal.</summary>
    public const decimal TargetCalorieMargin = 12m;

    public static decimal MacroCalories(decimal protein, decimal carbohydrates, decimal fat)
        => protein * 4 + carbohydrates * 4 + fat * 9;
}

namespace MealMind.Shared.Contracts.Dto.Nutrition;

public sealed class UserProfileDto
{
    public string Username { get; init; } = null!;
    public PersonalDataDto? PersonalData { get; init; }
    public List<NutritionTargetDto> NutritionTargets { get; init; } = [];
}

public sealed class PersonalDataDto
{
    public string Gender { get; init; } = null!;
    public DateOnly DateOfBirth { get; init; }
    public decimal Weight { get; init; }
    public decimal Height { get; init; }
    public decimal WeightTarget { get; init; }
    public string ActivityLevel { get; init; } = null!;
}

public sealed class NutritionTargetDto
{
    public Guid Id { get; init; }
    public decimal Calories { get; init; }
    public decimal ProteinGrams { get; init; }
    public decimal CarbohydratesGrams { get; init; }
    public decimal FatsGrams { get; init; }

    /// <summary>Liters per day.</summary>
    public decimal WaterIntake { get; init; }

    public List<DayOfWeek> ActiveDays { get; init; } = [];
}

namespace MealMind.Shared.Contracts.Dto.Nutrition;

public sealed class WeightEntryDto
{
    public DateOnly Date { get; init; }
    public decimal Weight { get; init; }
}

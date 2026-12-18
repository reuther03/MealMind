using System.Text.Json.Serialization;

namespace MealMind.Modules.AiChat.Application.Features.Payloads;

public record AnalyzedImageStructuredResponse
{
    /// <summary>Image analyze session - needed to send a correction or to save the result to the daily log.</summary>
    public Guid SessionId { get; init; }

    /// <summary>Id of this correction within the session; null for the first analysis of the photo.</summary>
    public Guid? CorrectionId { get; init; }

    public List<DetectedFoodResponse> DetectedFoods { get; init; } = [];
    public string FoodName { get; init; } = string.Empty;
    public string UserDescription { get; init; } = string.Empty;
    public decimal TotalMinEstimatedCalories => DetectedFoods.Sum(f => f.MinEstimatedCalories);
    public decimal TotalMaxEstimatedCalories => DetectedFoods.Sum(f => f.MaxEstimatedCalories);
    public decimal TotalMinEstimatedProteins => DetectedFoods.Sum(f => f.MinEstimatedProteins);
    public decimal TotalMaxEstimatedProteins => DetectedFoods.Sum(f => f.MaxEstimatedProteins);
    public decimal TotalMinEstimatedFats => DetectedFoods.Sum(f => f.MinEstimatedFats);
    public decimal TotalMaxEstimatedFats => DetectedFoods.Sum(f => f.MaxEstimatedFats);
    public decimal TotalMinEstimatedCarbohydrates => DetectedFoods.Sum(f => f.MinEstimatedCarbohydrates);
    public decimal TotalMaxEstimatedCarbohydrates => DetectedFoods.Sum(f => f.MaxEstimatedCarbohydrates);
    public decimal TotalConfidenceScore => DetectedFoods.Count == 0 ? 0 : DetectedFoods.Average(f => f.ConfidenceScore);
    public decimal TotalQuantityInGrams => DetectedFoods.Sum(f => f.QuantityInGrams);

    // Stored with the analysis, but not sent back - the client already has the photo.
    [JsonIgnore]
    public byte[] ImageBytes { get; init; } = [];
}

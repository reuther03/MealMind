using MealMind.Client.Infrastructure.Abstractions;
using MealMind.Client.Presentation.Components;
using MealMind.Shared.Contracts.Dto.Nutrition;

namespace MealMind.Client.Presentation.Pages.Progress;

/// <summary>Average weight of one Monday-Sunday week; Delta is vs the previous calendar week (null if it has no data).</summary>
public sealed record WeekAverage(DateOnly Start, DateOnly End, decimal Average, int Days, decimal? Delta)
{
    // "d" alone would be the short date pattern, so the day number comes from End.Day.
    public string Range => Start.Month == End.Month
        ? $"{Start:MMM d}–{End.Day}"
        : $"{Start:MMM d} – {End:MMM d}";
}

/// <summary>Shared weight helpers for the Home tile and the Progress page.</summary>
public static class WeightStats
{
    public static string WeightsUrl(DateOnly from, DateOnly to)
        => $"{IApiClient.NutritionModulePrefix}/daily-log/weights?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public static DateOnly WeekStart(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    public static List<ChartPoint> ToPoints(IEnumerable<WeightEntryDto> weights)
        => weights.OrderBy(w => w.Date).Select(w => new ChartPoint(w.Date, w.Weight)).ToList();

    /// <summary>Monday-Sunday averages, newest week first.</summary>
    public static List<WeekAverage> WeeklyAverages(IEnumerable<WeightEntryDto> weights)
    {
        var weeks = weights
            .GroupBy(w => WeekStart(w.Date))
            .OrderBy(g => g.Key)
            .Select(g => (Start: g.Key, Average: Math.Round(g.Average(w => w.Weight), 1), Days: g.Count()))
            .ToList();

        var result = new List<WeekAverage>(weeks.Count);
        for (var i = 0; i < weeks.Count; i++)
        {
            // Only against the calendar week right before - a gap week means "no comparison", not "vs some older week".
            decimal? delta = i > 0 && weeks[i - 1].Start == weeks[i].Start.AddDays(-7)
                ? weeks[i].Average - weeks[i - 1].Average
                : null;
            result.Add(new WeekAverage(weeks[i].Start, weeks[i].Start.AddDays(6), weeks[i].Average, weeks[i].Days, delta));
        }

        result.Reverse();
        return result;
    }

    public static string FormatDelta(decimal? delta, string unit = "kg")
        => delta switch
        {
            null => "–",
            > 0 => $"+{delta:0.0} {unit}",
            < 0 => $"{delta:0.0} {unit}",
            _ => $"0.0 {unit}"
        };
}

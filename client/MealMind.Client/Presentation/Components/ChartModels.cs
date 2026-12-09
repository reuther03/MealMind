using System.Globalization;

namespace MealMind.Client.Presentation.Components;

/// <summary>One point of a time series (e.g. weight on a day).</summary>
public readonly record struct ChartPoint(DateOnly Date, decimal Value);

/// <summary>One bar with an optional goal marker; <see cref="Tooltip"/> is shown on hover/focus.</summary>
public sealed record BarDatum(string Label, decimal Value, decimal? Goal, string Tooltip);

internal static class ChartMath
{
    /// <summary>SVG attributes need '.' decimals regardless of the UI culture.</summary>
    public static string F(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>A "nice" step (1/2/5 x 10^n) giving at most <paramref name="maxTicks"/> intervals.</summary>
    public static double NiceStep(double range, int maxTicks)
    {
        if (range <= 0)
            return 1;

        var rough = range / maxTicks;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(rough)));
        foreach (var factor in new[] { 1d, 2d, 5d, 10d })
        {
            if (factor * magnitude >= rough)
                return factor * magnitude;
        }

        return 10 * magnitude;
    }
}

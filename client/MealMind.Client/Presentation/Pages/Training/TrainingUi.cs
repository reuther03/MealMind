using MealMind.Client.Infrastructure.Abstractions;
using MealMind.Shared.Contracts.Dto.Training;
using MealMind.Shared.Contracts.Result;

namespace MealMind.Client.Presentation.Pages.Training;

public enum SessionStatus
{
    /// <summary>Created but never started - acts as the workout template that gets cloned on start.</summary>
    Template,
    InProgress,
    Completed
}

/// <summary>Shared helpers for the Training pages (labels, routes, API paths).</summary>
public static class TrainingUi
{
    public const string Api = IApiClient.TrainingModulePrefix;

    public static readonly DayOfWeek[] WeekOrder =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
    ];

    // Backend enum SetType: Warmup = 0, Working = 1, DropSet = 2.
    public static readonly (int Value, string Name, string Label)[] SetTypes =
    [
        (0, "Warmup", "Warm-up"),
        (1, "Working", "Working"),
        (2, "DropSet", "Drop set")
    ];

    public static readonly string[] MuscleGroups =
        ["Chest", "Back", "Legs", "Shoulders", "Biceps", "Triceps", "Abs", "Other"];

    public static DayOfWeek Today => DateTime.Now.DayOfWeek;

    public static string ShortDay(DayOfWeek day) => day.ToString()[..2];

    public static int SetTypeValue(string? name)
        => SetTypes.FirstOrDefault(t => t.Name == name) is { Name: not null } match ? match.Value : 1;

    public static SessionStatus StatusOf(DateTime? startedAt, DateTime? endedAt)
        => endedAt.HasValue ? SessionStatus.Completed
            : startedAt.HasValue ? SessionStatus.InProgress
            : SessionStatus.Template;

    public static SessionStatus StatusOf(TrainingSessionDto s) => StatusOf(s.StartedAt, s.EndedAt);

    public static string PlanUrl(Guid planId) => $"/training/{planId}";

    public static string SessionUrl(Guid planId, Guid sessionId) => $"/training/{planId}/session/{sessionId}";

    public static string RelativeDay(DateTime? utc)
    {
        if (utc is null)
            return "never";

        var days = (DateTime.Now.Date - utc.Value.ToLocalTime().Date).Days;
        return days switch
        {
            <= 0 => "today",
            1 => "yesterday",
            < 7 => $"{days} days ago",
            _ => utc.Value.ToLocalTime().ToString("MMM d")
        };
    }

    /// <summary>Clones a template or a finished session into a new, started session and returns the new session id.</summary>
    public static async Task<Result<Guid>> StartSessionAsync(IApiClient api, Guid planId, Guid sourceSessionId)
    {
        var start = await api.PostAsync<Guid>($"{Api}/training-plans/{planId}/sessions/{sourceSessionId}/start");

        return start.IsSuccess && start.Value != Guid.Empty
            ? Result<Guid>.Ok(start.Value)
            : Result<Guid>.BadRequest(start.Message ?? "Failed to start the workout.");
    }

    public static string Duration(DateTime? startedAt, DateTime? endedAt)
    {
        if (startedAt is null)
            return "-";

        var span = (endedAt ?? DateTime.UtcNow) - startedAt.Value;
        if (span < TimeSpan.Zero)
            span = TimeSpan.Zero;

        return span.TotalHours >= 1
            ? $"{(int)span.TotalHours}h {span.Minutes:00}m"
            : $"{span.Minutes}m {span.Seconds:00}s";
    }
}

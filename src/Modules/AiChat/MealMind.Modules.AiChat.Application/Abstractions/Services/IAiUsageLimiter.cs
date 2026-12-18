using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Contracts.Result;

namespace MealMind.Modules.AiChat.Application.Abstractions.Services;

/// <summary>The only way to call the paid AI model: every call goes through a daily limit first.</summary>
public interface IAiUsageLimiter
{
    /// <summary>
    /// Takes one place in the daily limit of the user and of the whole application, then runs <paramref name="call"/>.
    /// <list type="bullet">
    /// <item>No place left: <paramref name="call"/> is not run, BadRequest is returned and nothing is counted.</item>
    /// <item>Google answered with an error (HttpOperationException with a status code): the place is given back.</item>
    /// <item>Cancellation, timeout or an unreadable answer (JsonException): the place stays taken, Google may have charged for it.</item>
    /// </list>
    /// </summary>
    Task<Result<T>> ExecuteAsync<T>(UserId userId, SubscriptionTier tier, AiUsageKind kind, Func<Task<T>> call,
        CancellationToken cancellationToken = default);
}

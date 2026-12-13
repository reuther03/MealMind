using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Contracts.Result;

namespace MealMind.Modules.AiChat.Tests.Unit;

/// <summary>Records what a handler asked for. The real counting is covered by the integration tests.</summary>
internal sealed class FakeAiUsageLimiter : IAiUsageLimiter
{
    public const string LimitMessage = "limit reached";

    public bool LimitReached { get; set; }
    public List<(UserId UserId, SubscriptionTier Tier, AiUsageKind Kind)> Calls { get; } = [];

    public async Task<Result<T>> ExecuteAsync<T>(UserId userId, SubscriptionTier tier, AiUsageKind kind, Func<Task<T>> call,
        CancellationToken cancellationToken = default)
    {
        Calls.Add((userId, tier, kind));

        return LimitReached
            ? Result<T>.BadRequest(LimitMessage)
            : Result<T>.Ok(await call());
    }
}

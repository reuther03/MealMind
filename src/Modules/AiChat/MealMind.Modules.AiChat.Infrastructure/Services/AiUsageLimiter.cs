using System.Text.Json;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Application.Options;
using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Modules.AiChat.Infrastructure.Database;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Contracts.Result;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;

namespace MealMind.Modules.AiChat.Infrastructure.Services;

internal sealed class AiUsageLimiter : IAiUsageLimiter
{
    private readonly AiChatDbContext _dbContext;
    private readonly ConfigOptions _options;

    public AiUsageLimiter(AiChatDbContext dbContext, IOptions<ConfigOptions> options)
    {
        _dbContext = dbContext;
        _options = options.Value;
    }

    public async Task<Result<T>> ExecuteAsync<T>(UserId userId, SubscriptionTier tier, AiUsageKind kind,
        Func<Task<T>> call, CancellationToken cancellationToken = default)
    {
        var userLimit = AiUsageLimits.For(tier, kind);
        var day = DateOnly.FromDateTime(DateTime.UtcNow);

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var tryTakePlaceUserResult = await TryTakePlaceAsync(userId.Value, day, kind, userLimit, cancellationToken);

        if (!tryTakePlaceUserResult.IsSuccess)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Result<T>.BadRequest("This AI feature is not available on your plan.");
        }

        // The Total row is shared by all users, so it is locked only when this user still has a free place.
        var hasPlace = tryTakePlaceUserResult.Value
                       && (await TryTakePlaceAsync(AiUsage.AppUserId, day, AiUsageKind.Total, _options.DailyCallsLimit, cancellationToken)).Value;

        if (!hasPlace)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Result<T>.BadRequest("The daily AI limit has been reached. Please try again tomorrow.");
        }

        await transaction.CommitAsync(cancellationToken);

        try
        {
            var result = await call();
            return Result<T>.Ok(result);
        }
        catch (HttpOperationException e) when (e.StatusCode is not null)
        {
            await GiveBackPlaceAsync(userId.Value, day, kind);
            await GiveBackPlaceAsync(AiUsage.AppUserId, day, AiUsageKind.Total);
            return Result<T>.BadRequest("The AI service is temporarily unavailable. Please try again.");
        }
        catch (Exception e) when (e is HttpOperationException or JsonException)
        {
            return Result<T>.InternalServerError("The AI answer could not be read. Please try again.");
        }
        catch (KernelException)
        {
            // Thrown e.g. when Google's safety filter blocks the prompt.
            return Result<T>.BadRequest("The AI could not answer this request. Please change it and try again.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // A timeout, not a user who closed the page.
            return Result<T>.InternalServerError("The AI took too long to answer. Please try again.");
        }
    }

    private async Task<Result<bool>> TryTakePlaceAsync(Guid userId, DateOnly day, AiUsageKind kind, int limit,
        CancellationToken ct)
    {
        if (limit <= 0)
            return Result<bool>.BadRequest("Limit is zero or negative.");

        var result = await _dbContext.Database.ExecuteSqlAsync($"""
                                                                INSERT INTO aichat."AiUsages" ("UserId", "Day", "Kind", "Count")
                                                                VALUES ({userId}, {day}, {kind.ToString()}, 1)
                                                                ON CONFLICT ("UserId", "Day", "Kind")
                                                                DO UPDATE SET "Count" = "AiUsages"."Count" + 1
                                                                WHERE "AiUsages"."Count" < {limit}
                                                                """, ct);

        return Result<bool>.Ok(result > 0);
    }

    private async Task GiveBackPlaceAsync(Guid userId, DateOnly day, AiUsageKind kind)
    {
        await _dbContext.Database.ExecuteSqlAsync($"""
                                                   UPDATE aichat."AiUsages"
                                                   SET "Count" = "Count" - 1
                                                   WHERE "UserId" = {userId}
                                                     AND "Day" = {day}
                                                     AND "Kind" = {kind.ToString()}
                                                     AND "Count" > 0
                                                   """, CancellationToken.None);
    }
}

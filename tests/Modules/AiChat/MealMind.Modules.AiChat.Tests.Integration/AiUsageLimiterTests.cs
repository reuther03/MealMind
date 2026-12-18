using System.Net;
using System.Text.Json;
using MealMind.Modules.AiChat.Application.Options;
using MealMind.Modules.AiChat.Domain.AiChatUser;
using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Modules.AiChat.Infrastructure.Services;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Contracts.Result;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;

namespace MealMind.Modules.AiChat.Tests.Integration;

public sealed class AiUsageLimiterTests
{
    private const int AppLimit = 500;
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(5);

    private AiChatIntegrationHarness _harness = null!;

    [Before(Test)]
    public async Task SetUpAsync() => _harness = await AiChatIntegrationHarness.CreateAsync();

    [Test]
    public async Task ConcurrentCallsRespectUserLimit()
    {
        var userId = UserId.New();
        var users = Enumerable.Repeat(userId, 50).ToArray();

        var (results, callCount) = await RunConcurrentChatCallsAsync(users, AppLimit);

        await Assert.That(callCount).IsEqualTo(10);
        await Assert.That(results.Count(result => result.IsSuccess)).IsEqualTo(10);
        await Assert.That(results.Count(IsLimitRejection)).IsEqualTo(40);
        await AssertUsageAsync(userId, AiUsageKind.Chat, 10, 10);
    }

    [Test]
    public async Task ConcurrentCallsRespectAppLimitWithoutChargingRejectedUsers()
    {
        var users = Enumerable.Range(0, 50).Select(_ => UserId.New()).ToArray();

        var (results, callCount) = await RunConcurrentChatCallsAsync(users, 10);

        await Assert.That(callCount).IsEqualTo(10);
        await Assert.That(results.Count(result => result.IsSuccess)).IsEqualTo(10);
        await Assert.That(results.Count(IsLimitRejection)).IsEqualTo(40);

        await using var dbContext = _harness.CreateDbContext();
        var usage = await dbContext.Set<AiUsage>().AsNoTracking().ToListAsync();
        await Assert.That(usage.Where(row => row.UserId == AiUsage.AppUserId && row.Kind == AiUsageKind.Total)
            .Sum(row => row.Count)).IsEqualTo(10);
        foreach (var (userId, result) in users.Zip(results))
        {
            var userCount = usage.Where(row => row.UserId == userId.Value && row.Kind == AiUsageKind.Chat)
                .Sum(row => row.Count);
            await Assert.That(userCount).IsEqualTo(result.IsSuccess ? 1 : 0);
        }
    }

    [Test]
    public async Task ZeroUserLimitRejectsWithoutRunningOrCountingCall()
    {
        var userId = UserId.New();
        var callRan = false;

        var result = await ExecuteAsync(userId, AiUsageKind.ImageAnalysis, () =>
        {
            callRan = true;
            return SuccessfulCall();
        });

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.Message).IsEqualTo("This AI feature is not available on your plan.");
        await Assert.That(callRan).IsFalse();
        await AssertUsageAsync(userId, AiUsageKind.ImageAnalysis, 0, 0);
    }

    [Test]
    public async Task HttpErrorWithStatusCodeReturnsBothReservations()
    {
        var userId = UserId.New();
        var callRan = false;

        var result = await ExecuteAsync(userId, AiUsageKind.Chat, () =>
        {
            callRan = true;
            return Task.FromException<int>(new HttpOperationException { StatusCode = HttpStatusCode.ServiceUnavailable });
        });

        await Assert.That(callRan).IsTrue();
        await Assert.That(result.IsSuccess).IsFalse();
        await AssertUsageAsync(userId, AiUsageKind.Chat, 0, 0);
    }

    [Test]
    public async Task HttpErrorWithoutStatusCodeKeepsBothReservations()
    {
        var userId = UserId.New();

        var result = await ExecuteAsync(userId, AiUsageKind.Chat,
            () => Task.FromException<int>(new HttpOperationException()));

        await Assert.That(result.IsSuccess).IsFalse();
        await AssertUsageAsync(userId, AiUsageKind.Chat, 1, 1);
    }

    [Test]
    public async Task InvalidJsonKeepsBothReservations()
    {
        var userId = UserId.New();

        var result = await ExecuteAsync(userId, AiUsageKind.Chat,
            () => Task.FromException<int>(new JsonException()));

        await Assert.That(result.IsSuccess).IsFalse();
        await AssertUsageAsync(userId, AiUsageKind.Chat, 1, 1);
    }

    [Test]
    public async Task BlockedPromptReturnsReadableErrorAndKeepsBothReservations()
    {
        var userId = UserId.New();

        var result = await ExecuteAsync(userId, AiUsageKind.Chat,
            () => Task.FromException<int>(new KernelException("Prompt was blocked due to Gemini API safety reasons.")));

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.Message).IsEqualTo("The AI could not answer this request. Please change it and try again.");
        await AssertUsageAsync(userId, AiUsageKind.Chat, 1, 1);
    }

    [Test]
    public async Task TimeoutReturnsReadableErrorAndKeepsBothReservations()
    {
        var userId = UserId.New();

        var result = await ExecuteAsync(userId, AiUsageKind.Chat,
            () => Task.FromException<int>(new TaskCanceledException()));

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.Message).IsEqualTo("The AI took too long to answer. Please try again.");
        await AssertUsageAsync(userId, AiUsageKind.Chat, 1, 1);
    }

    [Test]
    public async Task ExhaustedUserDoesNotWaitForSharedTotalRow()
    {
        var userId = UserId.New();
        for (var i = 0; i < 10; i++)
            await ExecuteAsync(userId, AiUsageKind.Chat, SuccessfulCall);

        await using var dbContext = _harness.CreateDbContext();
        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        await dbContext.Set<AiUsage>().Where(row => row.Kind == AiUsageKind.Total)
            .ExecuteUpdateAsync(row => row.SetProperty(x => x.Count, x => x.Count));

        var rejected = await ExecuteAsync(userId, AiUsageKind.Chat, SuccessfulCall).WaitAsync(CallTimeout);

        await Assert.That(IsLimitRejection(rejected)).IsTrue();
    }

    [Test]
    public async Task CancellationPropagatesAndKeepsBothReservations()
    {
        var userId = UserId.New();
        using var cancellation = new CancellationTokenSource();
        var cancellationPropagated = false;

        try
        {
            await ExecuteAsync(userId, AiUsageKind.Chat, () =>
            {
                cancellation.Cancel();
                return Task.FromCanceled<int>(cancellation.Token);
            }, cancellationToken: cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            cancellationPropagated = true;
        }

        await Assert.That(cancellation.IsCancellationRequested).IsTrue();
        await Assert.That(cancellationPropagated).IsTrue();
        await AssertUsageAsync(userId, AiUsageKind.Chat, 1, 1);
    }

    [Test]
    public async Task ExhaustedChatLimitDoesNotBlockAnotherKindOrUser()
    {
        var userId = UserId.New();
        var otherUserId = UserId.New();
        for (var i = 0; i < 10; i++)
        {
            var acceptedChat = await ExecuteAsync(userId, AiUsageKind.Chat, SuccessfulCall);
            await Assert.That(acceptedChat.IsSuccess).IsTrue();
        }

        var rejectedChat = await ExecuteAsync(userId, AiUsageKind.Chat, SuccessfulCall);
        var foodTags = await ExecuteAsync(userId, AiUsageKind.FoodTags, SuccessfulCall);
        var otherUsersChat = await ExecuteAsync(otherUserId, AiUsageKind.Chat, SuccessfulCall);

        await Assert.That(IsLimitRejection(rejectedChat)).IsTrue();
        await Assert.That(foodTags.IsSuccess).IsTrue();
        await Assert.That(otherUsersChat.IsSuccess).IsTrue();
        await AssertUsageAsync(userId, AiUsageKind.Chat, 10, 12);
        await AssertUsageAsync(userId, AiUsageKind.FoodTags, 1, 12);
        await AssertUsageAsync(otherUserId, AiUsageKind.Chat, 1, 12);
    }

    [Test]
    public async Task SecondCallCanFinishWhileFirstCallIsStillRunning()
    {
        var userId = UserId.New();
        var firstCallStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirstCall = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = ExecuteAsync(userId, AiUsageKind.Chat, async () =>
        {
            firstCallStarted.SetResult();
            await releaseFirstCall.Task;
            return 1;
        });

        try
        {
            var started = await Task.WhenAny(firstCallStarted.Task, first).WaitAsync(CallTimeout);
            if (started == first)
                await first;
            await Assert.That(firstCallStarted.Task.IsCompletedSuccessfully).IsTrue();

            var second = await ExecuteAsync(userId, AiUsageKind.Chat, SuccessfulCall).WaitAsync(CallTimeout);

            await Assert.That(second.IsSuccess).IsTrue();
            await Assert.That(first.IsCompleted).IsFalse();
        }
        finally
        {
            releaseFirstCall.SetResult();
            await first.WaitAsync(CallTimeout);
        }

        await Assert.That((await first).IsSuccess).IsTrue();
        await AssertUsageAsync(userId, AiUsageKind.Chat, 2, 2);
    }

    [Test]
    public async Task LimiterDoesNotSaveOtherTrackedChanges()
    {
        var userId = UserId.New();
        await using var dbContext = _harness.CreateDbContext();
        var user = AiChatUser.Create(userId);
        dbContext.AiChatUsers.Add(user);
        await dbContext.SaveChangesAsync();
        user.ChangeTier(SubscriptionTier.Standard);

        var limiter = new AiUsageLimiter(dbContext, Options.Create(new ConfigOptions { DailyCallsLimit = AppLimit }));
        var result = await limiter.ExecuteAsync(userId, SubscriptionTier.Free, AiUsageKind.Chat, SuccessfulCall);

        await Assert.That(result.IsSuccess).IsTrue();
        await using var readContext = _harness.CreateDbContext();
        var persistedUser = await readContext.AiChatUsers.AsNoTracking().SingleAsync();
        await Assert.That(persistedUser.Tier).IsEqualTo(SubscriptionTier.Free);
        await AssertUsageAsync(userId, AiUsageKind.Chat, 1, 1);
    }

    private async Task<(Result<int>[] Results, int CallCount)> RunConcurrentChatCallsAsync(UserId[] users, int appLimit)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callCount = 0;
        var pending = users.Select(async userId =>
        {
            await start.Task;
            return await ExecuteAsync(userId, AiUsageKind.Chat, async () =>
            {
                Interlocked.Increment(ref callCount);
                await Task.Delay(TimeSpan.FromMilliseconds(250));
                return 1;
            }, appLimit);
        }).ToArray();

        start.SetResult();
        var results = await Task.WhenAll(pending);
        return (results, callCount);
    }

    private async Task<Result<int>> ExecuteAsync(UserId userId, AiUsageKind kind, Func<Task<int>> call,
        int appLimit = AppLimit, CancellationToken cancellationToken = default)
    {
        await using var dbContext = _harness.CreateDbContext();
        var limiter = new AiUsageLimiter(dbContext, Options.Create(new ConfigOptions { DailyCallsLimit = appLimit }));
        return await limiter.ExecuteAsync(userId, SubscriptionTier.Free, kind, call, cancellationToken);
    }

    private async Task AssertUsageAsync(UserId userId, AiUsageKind kind, int expectedUserCount, int expectedTotal)
    {
        await using var dbContext = _harness.CreateDbContext();
        var usage = dbContext.Set<AiUsage>();
        var userCount = await usage.Where(row => row.UserId == userId.Value && row.Kind == kind)
            .SumAsync(row => row.Count);
        var total = await usage.Where(row => row.UserId == AiUsage.AppUserId && row.Kind == AiUsageKind.Total)
            .SumAsync(row => row.Count);
        await Assert.That(userCount).IsEqualTo(expectedUserCount);
        await Assert.That(total).IsEqualTo(expectedTotal);
    }

    private static bool IsLimitRejection(Result result) =>
        !result.IsSuccess && result.Message == "The daily AI limit has been reached. Please try again tomorrow.";

    private static Task<int> SuccessfulCall() => Task.FromResult(1);
}

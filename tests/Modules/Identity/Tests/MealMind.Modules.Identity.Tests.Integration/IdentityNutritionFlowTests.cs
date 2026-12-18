using System.IdentityModel.Tokens.Jwt;
using MealMind.Modules.Identity.Application.Features.Commands.SignInCommand;
using MealMind.Modules.Identity.Application.Features.Commands.SignUpCommand;
using MealMind.Modules.Identity.Application.Features.Queries;
using MealMind.Modules.Identity.Infrastructure.Database;
using MealMind.Modules.Nutrition.Application.Features.Queries.GetDailyLogQuery;
using MealMind.Modules.Nutrition.Domain.Food;
using MealMind.Modules.Nutrition.Infrastructure.Database;
using MealMind.Services.Outbox.Database;
using MealMind.Services.Outbox.OutboxEvents;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.Nutrition;
using MealMind.Shared.Contracts.Types;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MealMind.Modules.Identity.Tests.Integration;

public class IdentityNutritionFlowTests
{
    private static SignUpCommand CreateValidSignUp(string email = "jan.kowalski@mealmind.local", string username = "JanKowalski")
    {
        var weekdays = new List<DayOfWeek>
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday
        };
        var weekend = new List<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday };

        return new SignUpCommand(
            username,
            email,
            "StrongPass123!",
            new PersonalDataPayload(
                Gender.Male,
                new DateOnly(1998, 5, 14),
                82m,
                180m,
                78m,
                ActivityLevel.Moderate),
            [
                new NutritionTargetPayload(
                    2200m,
                    new NutritionInGramsPayload { ProteinInGrams = 165m, CarbohydratesInGrams = 250m, FatsInGrams = 60m },
                    null,
                    2.5m,
                    weekdays),
                new NutritionTargetPayload(
                    2500m,
                    new NutritionInGramsPayload { ProteinInGrams = 175m, CarbohydratesInGrams = 270m, FatsInGrams = 80m },
                    null,
                    2.5m,
                    weekend)
            ]);
    }

    [Test]
    public async Task SignUp_ShouldPersistIdentityUser_EmitOutbox_AndProvisionNutritionProfileWith90DailyLogs()
    {
        await using var harness = new IdentityIntegrationHarness();

        // 1. Sign up in Identity module
        Guid createdUserId;
        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var signUpResult = await sender.Send(CreateValidSignUp());

            await Assert.That(signUpResult.IsSuccess).IsTrue();
            await Assert.That(signUpResult.Value).IsNotEqualTo(Guid.Empty);
            createdUserId = signUpResult.Value;
        }

        // 2. Verify Identity persistence and pending outbox events
        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var identityDb = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var user = await identityDb.IdentityUsers.SingleOrDefaultAsync(x => x.Id == UserId.From(createdUserId));
            await Assert.That(user).IsNotNull();
            await Assert.That(user!.Email.Value).IsEqualTo("jan.kowalski@mealmind.local");

            var outboxDb = scope.ServiceProvider.GetRequiredService<OutboxDbContext>();
            var pendingEvents = await outboxDb.OutboxEvents.ToListAsync();
            await Assert.That(pendingEvents.Count).IsEqualTo(2);
            await Assert.That(pendingEvents.All(e => e.State == EventState.Pending)).IsTrue();
        }

        // 3. Process outbox -> dispatches IdentityUserCreatedEvent to Nutrition module
        var processedCount = await harness.ProcessPendingOutboxEventsAsync();
        await Assert.That(processedCount).IsEqualTo(2);

        // 4. Verify Nutrition module provisioned UserProfile, PersonalData, NutritionTargets, and 90 DailyLogs
        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var nutritionDb = scope.ServiceProvider.GetRequiredService<NutritionDbContext>();
            var profile = await nutritionDb.UserProfiles
                .Include(x => x.NutritionTargets)
                .ThenInclude(t => t.ActiveDays)
                .SingleOrDefaultAsync(x => x.Id == UserId.From(createdUserId));

            await Assert.That(profile).IsNotNull();
            await Assert.That(profile!.PersonalData).IsNotNull();
            await Assert.That(profile.PersonalData!.Weight).IsEqualTo(82m);
            await Assert.That(profile.NutritionTargets.Count).IsEqualTo(2);

            var dailyLogs = await nutritionDb.DailyLogs
                .Include(x => x.Meals)
                .Where(x => x.UserId == UserId.From(createdUserId))
                .ToListAsync();

            await Assert.That(dailyLogs.Count).IsEqualTo(90);

            var weekdayLog = dailyLogs.First(d => d.CurrentDate.DayOfWeek == DayOfWeek.Monday);
            var weekendLog = dailyLogs.First(d => d.CurrentDate.DayOfWeek == DayOfWeek.Saturday);

            await Assert.That(weekdayLog.CaloriesGoal).IsEqualTo(2200m);
            await Assert.That(weekendLog.CaloriesGoal).IsEqualTo(2500m);
            await Assert.That(weekdayLog.Meals.Count).IsEqualTo(Enum.GetValues<MealType>().Length);
        }

        // 5. Verify GetDailyLogQuery works for the newly registered user
        harness.CurrentUser.SetUser(UserId.From(createdUserId), "jan.kowalski@mealmind.local", "JanKowalski");
        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var dailyLogResult = await sender.Send(new GetDailyLogQuery(today));

            await Assert.That(dailyLogResult.IsSuccess).IsTrue();
            await Assert.That(dailyLogResult.Value).IsNotNull();
            await Assert.That(dailyLogResult.Value!.CurrentDate).IsEqualTo(today);
            await Assert.That(dailyLogResult.Value.Meals.Count).IsEqualTo(Enum.GetValues<MealType>().Length);
        }
    }

    [Test]
    public async Task SignUp_DuplicateEmail_ShouldReturnBadRequest_AndNotWriteOutboxEvents()
    {
        await using var harness = new IdentityIntegrationHarness();

        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var first = await sender.Send(CreateValidSignUp("dup@mealmind.local", "FirstUser"));
            await Assert.That(first.IsSuccess).IsTrue();

            var second = await sender.Send(CreateValidSignUp("dup@mealmind.local", "SecondUser"));
            await Assert.That(second.IsSuccess).IsFalse();
            await Assert.That(second.StatusCode).IsEqualTo(400);
            await Assert.That(second.Message).IsEqualTo("Email already exists.");
        }

        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var outboxDb = scope.ServiceProvider.GetRequiredService<OutboxDbContext>();
            var count = await outboxDb.OutboxEvents.CountAsync();
            await Assert.That(count).IsEqualTo(2);
        }
    }

    [Test]
    public async Task SignUp_ThenSignIn_ShouldIssueValidJwt_AndGetCurrentUserReturnsUser()
    {
        await using var harness = new IdentityIntegrationHarness();

        Guid userId;
        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var signUp = await sender.Send(CreateValidSignUp("login@mealmind.local", "LoginUser"));
            await Assert.That(signUp.IsSuccess).IsTrue();
            userId = signUp.Value;

            var wrongPass = await sender.Send(new SignInCommand("login@mealmind.local", "WrongPassword1!"));
            await Assert.That(wrongPass.IsSuccess).IsFalse();
            await Assert.That(wrongPass.StatusCode).IsEqualTo(400);

            var signIn = await sender.Send(new SignInCommand("login@mealmind.local", "StrongPass123!"));
            await Assert.That(signIn.IsSuccess).IsTrue();
            await Assert.That(signIn.Value).IsNotNull();
            await Assert.That(signIn.Value!.UserId).IsEqualTo(userId);

            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(signIn.Value.Token);
            await Assert.That(jwt.Subject).IsEqualTo(userId.ToString());
        }

        harness.CurrentUser.SetUser(UserId.From(userId), "login@mealmind.local", "LoginUser");
        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var me = await sender.Send(new GetCurrentUserQuery());

            await Assert.That(me.Message).IsNull();
            await Assert.That(me.IsSuccess).IsTrue();
            await Assert.That(me.Value).IsNotNull();
            await Assert.That(me.Value!.Email).IsEqualTo("login@mealmind.local");
            await Assert.That(me.Value.Username).IsEqualTo("Loginuser");
        }
    }
}

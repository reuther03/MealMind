using MealMind.Modules.Nutrition.Application.Features.Commands.AddCustomFoodCommand;
using MealMind.Modules.Nutrition.Application.Features.Commands.AddFoodEntryCommand;
using MealMind.Modules.Nutrition.Application.Features.Commands.RemoveFoodEntryCommand;
using MealMind.Modules.Nutrition.Application.Features.Commands.UpdateDailyLogUserWeight;
using MealMind.Modules.Nutrition.Application.Features.Commands.UpdateFoodEntryCommand;
using MealMind.Modules.Nutrition.Application.Features.Queries.GetDailyLogQuery;
using MealMind.Modules.Nutrition.Application.Features.Queries.GetWeightHistoryQuery;
using MealMind.Modules.Nutrition.Domain.Food;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Events.AiChat;
using Microsoft.Extensions.DependencyInjection;

namespace MealMind.Modules.Nutrition.Tests.Integration;

public class NutritionFlowTests
{
    [Test]
    public async Task AddCustomFood_ThenAddUpdateAndRemoveFoodEntry_ShouldKeepDailyLogTotalsConsistent()
    {
        await using var harness = new NutritionIntegrationHarness();
        await harness.SeedUserAsync();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        Guid foodId;
        Guid entryId;

        // 1. Add custom food (200 kcal, 30g P, 10g C, 5g F per 100g)
        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var addFoodResult = await sender.Send(new AddCustomFoodCommand(
                "Grilled Chicken",
                null,
                new NutritionPer100G(200m, 30m, 10m, 5m, 0.5m),
                "https://img.mealmind.local/chicken.jpg",
                "LocalFarm",
                [Category.Poultry],
                [DietaryTag.HighProtein],
                IsPrivate: true));

            await Assert.That(addFoodResult.IsSuccess).IsTrue();
            foodId = addFoodResult.Value;
        }

        // 2. Log 150g to Breakfast -> 300 kcal, 45g P, 15g C, 7.5g F
        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var addEntryResult = await sender.Send(new AddFoodEntryCommand(today, MealType.Breakfast, null, foodId, 150m));

            await Assert.That(addEntryResult.IsSuccess).IsTrue();
            entryId = addEntryResult.Value;
        }

        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var logResult = await sender.Send(new GetDailyLogQuery(today));

            await Assert.That(logResult.IsSuccess).IsTrue();
            var log = logResult.Value!;
            await Assert.That(log.TotalCalories).IsEqualTo(300m);
            await Assert.That(log.TotalProteins).IsEqualTo(45m);
            await Assert.That(log.TotalCarbohydrates).IsEqualTo(15m);
            await Assert.That(log.TotalFats).IsEqualTo(7.5m);
        }

        // 3. Update quantity to 200g and move to Dinner -> 400 kcal, 60g P
        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var updateResult = await sender.Send(new UpdateFoodEntryCommand(today, entryId, 200m, MealType.Dinner));

            await Assert.That(updateResult.IsSuccess).IsTrue();
        }

        Guid movedEntryId;
        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var log = (await sender.Send(new GetDailyLogQuery(today))).Value!;
            var breakfast = log.Meals.Single(m => m.MealType == (int)MealType.Breakfast);
            var dinner = log.Meals.Single(m => m.MealType == (int)MealType.Dinner);

            await Assert.That(breakfast.Foods).IsEmpty();
            await Assert.That(dinner.Foods.Count).IsEqualTo(1);
            await Assert.That(log.TotalCalories).IsEqualTo(400m);
            await Assert.That(log.TotalProteins).IsEqualTo(60m);
            movedEntryId = dinner.Foods.Single().Id;
        }

        // 4. Remove entry -> totals return to 0
        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var removeResult = await sender.Send(new RemoveFoodEntryCommand(today, movedEntryId));

            await Assert.That(removeResult.IsSuccess).IsTrue();
        }

        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var log = (await sender.Send(new GetDailyLogQuery(today))).Value!;

            await Assert.That(log.TotalCalories).IsEqualTo(0m);
            await Assert.That(log.Meals.SelectMany(m => m.Foods)).IsEmpty();
        }
    }

    [Test]
    public async Task ImageAnalyzeCreatedEvent_ExistingDay_ShouldAddFoodEntryAndUpdateTotals()
    {
        await using var harness = new NutritionIntegrationHarness();
        var userId = await harness.SeedUserAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
            await publisher.Publish(new ImageAnalyzeCreatedEvent(
                userId,
                "Avocado Toast",
                220m,
                480m,
                14m,
                42m,
                28m,
                today,
                (int)MealType.Lunch));
        }

        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var logResult = await sender.Send(new GetDailyLogQuery(today));

            await Assert.That(logResult.IsSuccess).IsTrue();
            var log = logResult.Value!;
            var lunch = log.Meals.Single(m => m.MealType == (int)MealType.Lunch);

            await Assert.That(lunch.Foods.Count).IsEqualTo(1);
            await Assert.That(lunch.Foods.First().FoodName).IsEqualTo("Avocado toast");
            await Assert.That(log.TotalCalories).IsEqualTo(480m);
            await Assert.That(log.TotalProteins).IsEqualTo(14m);
            await Assert.That(log.TotalCarbohydrates).IsEqualTo(42m);
            await Assert.That(log.TotalFats).IsEqualTo(28m);
        }
    }

    [Test]
    public async Task ImageAnalyzeCreatedEvent_DateOutsidePreCreatedWindow_ShouldCreateDailyLogWithTargetGoal()
    {
        await using var harness = new NutritionIntegrationHarness();
        var userId = await harness.SeedUserAsync(weekdayCalories: 2100m, weekendCalories: 2400m);

        // Pick a Saturday well beyond the 90-day pre-created window
        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(120);
        while (futureDate.DayOfWeek != DayOfWeek.Saturday)
            futureDate = futureDate.AddDays(1);

        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
            await publisher.Publish(new ImageAnalyzeCreatedEvent(
                userId,
                "Protein Shake",
                350m,
                260m,
                32m,
                18m,
                6m,
                futureDate,
                (int)MealType.Snack));
        }

        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var logResult = await sender.Send(new GetDailyLogQuery(futureDate));

            await Assert.That(logResult.IsSuccess).IsTrue();
            var log = logResult.Value!;
            await Assert.That(log.CaloriesGoal).IsEqualTo(2400m);
            await Assert.That(log.TotalCalories).IsEqualTo(260m);
        }
    }

    [Test]
    public async Task UpdateDailyLogUserWeight_ShouldPersistAndReturnInWeightHistory()
    {
        await using var harness = new NutritionIntegrationHarness();
        await harness.SeedUserAsync();

        var day1 = DateOnly.FromDateTime(DateTime.UtcNow);
        var day2 = day1.AddDays(2);

        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            await Assert.That((await sender.Send(new UpdateDailyLogUserWeight(day1, 64.5m))).IsSuccess).IsTrue();
            await Assert.That((await sender.Send(new UpdateDailyLogUserWeight(day2, 63.8m))).IsSuccess).IsTrue();
        }

        using (var scope = harness.ServiceProvider.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var history = await sender.Send(new GetWeightHistoryQuery(day1, day2));

            await Assert.That(history.IsSuccess).IsTrue();
            await Assert.That(history.Value!.Count).IsEqualTo(2);
            await Assert.That(history.Value[0].Weight).IsEqualTo(64.5m);
            await Assert.That(history.Value[1].Weight).IsEqualTo(63.8m);
        }
    }
}

using System.Reflection;
using MealMind.Modules.Nutrition.Application.Abstractions;
using MealMind.Modules.Nutrition.Application.Abstractions.Database;
using MealMind.Modules.Nutrition.Application.Abstractions.Services;
using MealMind.Modules.Nutrition.Application.Events.Integration;
using MealMind.Modules.Nutrition.Infrastructure.Database;
using MealMind.Modules.Nutrition.Infrastructure.Database.Repositories;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.Nutrition;
using MealMind.Shared.Contracts.Types;
using MealMind.Shared.Events.Identity;
using MealMind.Shared.Infrastructure.Postgres;
using MealMind.Shared.Infrastructure.Services;
using MealMind.Shared.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace MealMind.Modules.Nutrition.Tests.Integration;

internal sealed class NutritionIntegrationHarness : IAsyncDisposable
{
    public ServiceProvider ServiceProvider { get; }
    public TestUserService CurrentUser { get; } = new();
    public Mock<IOpenFoodFactsService> OpenFoodFactsMock { get; } = new();

    public NutritionIntegrationHarness()
    {
        var dbSuffix = Guid.NewGuid().ToString("N");
        var services = new ServiceCollection();

        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Warning));
        services.AddSingleton<IUserService>(CurrentUser);
        services.AddSingleton(OpenFoodFactsMock.Object);
        services.AddScoped<ISender, Sender>();
        services.AddScoped<IPublisher, Publisher>();

        services.AddDbContext<NutritionDbContext>(o => o.UseInMemoryDatabase($"nutrition-{dbSuffix}"));
        services.AddScoped<INutritionDbContext>(sp => sp.GetRequiredService<NutritionDbContext>());
        services.AddScoped<IUserProfileRepository, UserProfileRepository>();
        services.AddScoped<IDailyLogRepository, DailyLogRepository>();
        services.AddScoped<IFoodRepository, FoodRepository>();
        services.AddUnitOfWork<IUnitOfWork, UnitOfWork>();

        Assembly[] assemblies = [typeof(IdentityUserCreatedEventHandler).Assembly];
        services.AddMediatrWithFilters(assemblies);
        services.AddDecorators();

        ServiceProvider = services.BuildServiceProvider();
    }

    public async Task<UserId> SeedUserAsync(decimal weekdayCalories = 2100m, decimal weekendCalories = 2400m)
    {
        var userId = UserId.New();
        var email = $"user-{userId.Value:N}@mealmind.local";
        const string username = "NutritionUser";

        var weekdays = new List<DayOfWeek>
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday
        };
        var weekend = new List<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday };

        var ev = new IdentityUserCreatedEvent(
            userId,
            username,
            email,
            new PersonalDataPayload(
                Gender.Female,
                new DateOnly(1999, 3, 20),
                64m,
                168m,
                60m,
                ActivityLevel.Moderate),
            [
                new NutritionTargetPayload(
                    weekdayCalories,
                    new NutritionInGramsPayload { ProteinInGrams = 150m, CarbohydratesInGrams = 240m, FatsInGrams = 60m },
                    null,
                    2.2m,
                    weekdays),
                new NutritionTargetPayload(
                    weekendCalories,
                    new NutritionInGramsPayload { ProteinInGrams = 165m, CarbohydratesInGrams = 300m, FatsInGrams = 60m },
                    null,
                    2.2m,
                    weekend)
            ]);

        using var scope = ServiceProvider.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
        await publisher.Publish(ev);

        CurrentUser.SetUser(userId, email, username);
        return userId;
    }

    public ValueTask DisposeAsync() => ServiceProvider.DisposeAsync();
}

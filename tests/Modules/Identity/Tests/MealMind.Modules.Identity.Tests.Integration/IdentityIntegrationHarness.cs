using System.Reflection;
using MealMind.Modules.Identity.Application.Abstractions;
using MealMind.Modules.Identity.Application.Abstractions.Database;
using MealMind.Modules.Identity.Application.Features.Commands.SignUpCommand;
using MealMind.Modules.Identity.Infrastructure.Database;
using MealMind.Modules.Identity.Infrastructure.Database.Repositories;
using MealMind.Modules.Nutrition.Application.Abstractions.Database;
using MealMind.Modules.Nutrition.Application.Events.Integration;
using MealMind.Modules.Nutrition.Infrastructure.Database;
using MealMind.Modules.Nutrition.Infrastructure.Database.Repositories;
using MealMind.Services.Outbox;
using MealMind.Services.Outbox.Database;
using MealMind.Services.Outbox.OutboxEvents;
using MealMind.Shared.Abstractions.Auth;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Infrastructure.Auth;
using MealMind.Shared.Infrastructure.Postgres;
using MealMind.Shared.Infrastructure.Services;
using MealMind.Shared.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using IdentityUnitOfWork = MealMind.Modules.Identity.Infrastructure.Database.UnitOfWork;
using NutritionUnitOfWork = MealMind.Modules.Nutrition.Infrastructure.Database.UnitOfWork;
using INutritionUnitOfWork = MealMind.Modules.Nutrition.Application.Abstractions.IUnitOfWork;

namespace MealMind.Modules.Identity.Tests.Integration;

internal sealed class IdentityIntegrationHarness : IAsyncDisposable
{
    public ServiceProvider ServiceProvider { get; }
    public TestUserService CurrentUser { get; } = new();

    public IdentityIntegrationHarness()
    {
        var dbSuffix = Guid.NewGuid().ToString("N");
        var services = new ServiceCollection();

        services.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Warning);
            builder.AddProvider(new ErrorEchoLoggerProvider());
        });

        services.AddSingleton(Options.Create(new JwtOptions
        {
            Issuer = "MealMind.Tests",
            Audience = "MealMind.Tests",
            SecretKey = "SuperSecretIntegrationTestSigningKey_32CharsMin!",
            Expiry = TimeSpan.FromHours(12)
        }));
        services.AddSingleton<IJwtProvider, JwtProvider>();
        services.AddSingleton<IUserService>(CurrentUser);
        services.AddScoped<ISender, Sender>();
        services.AddScoped<IPublisher, Publisher>();

        // Identity module (InMemory EF Core)
        services.AddDbContext<IdentityDbContext>(o => o.UseInMemoryDatabase($"identity-{dbSuffix}"));
        services.AddScoped<IIdentityDbContext>(sp => sp.GetRequiredService<IdentityDbContext>());
        services.AddScoped<IIdentityUserRepository, IdentityUserRepository>();
        services.AddUnitOfWork<IUnitOfWork, IdentityUnitOfWork>();

        // Outbox service (InMemory EF Core — still exercises OutboxEventConfiguration JSON converter)
        services.AddDbContext<OutboxDbContext>(o => o.UseInMemoryDatabase($"outbox-{dbSuffix}"));
        services.AddScoped<IOutboxService, OutboxService>();

        // Nutrition module (InMemory EF Core) for cross-module integration event consumption
        services.AddDbContext<NutritionDbContext>(o => o.UseInMemoryDatabase($"nutrition-{dbSuffix}"));
        services.AddScoped<INutritionDbContext>(sp => sp.GetRequiredService<NutritionDbContext>());
        services.AddScoped<IUserProfileRepository, UserProfileRepository>();
        services.AddScoped<IDailyLogRepository, DailyLogRepository>();
        services.AddScoped<IFoodRepository, FoodRepository>();
        services.AddUnitOfWork<INutritionUnitOfWork, NutritionUnitOfWork>();

        Assembly[] assemblies =
        [
            typeof(SignUpCommand).Assembly,
            typeof(IdentityUserCreatedEventHandler).Assembly
        ];
        services.AddMediatrWithFilters(assemblies);
        services.AddDecorators();

        ServiceProvider = services.BuildServiceProvider();
    }

    public async Task<int> ProcessPendingOutboxEventsAsync(CancellationToken ct = default)
    {
        using var scope = ServiceProvider.CreateScope();
        var outboxDb = scope.ServiceProvider.GetRequiredService<OutboxDbContext>();

        var pending = await outboxDb.OutboxEvents
            .Where(x => x.State == EventState.Pending || x.State == EventState.Failed)
            .OrderBy(x => x.CreatedOn)
            .ToListAsync(ct);

        foreach (var ev in pending)
        {
            using var publishScope = ServiceProvider.CreateScope();
            var publisher = publishScope.ServiceProvider.GetRequiredService<IPublisher>();
            await publisher.Publish(ev.Payload, ct);
            ev.SetProcessed();
        }

        await outboxDb.SaveChangesAsync(ct);
        return pending.Count;
    }

    public ValueTask DisposeAsync() => ServiceProvider.DisposeAsync();
}

file sealed class ErrorEchoLoggerProvider : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new ErrorEchoLogger();
    public void Dispose() { }

    private sealed class ErrorEchoLogger : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
                Console.WriteLine($"[ERROR] {formatter(state, exception)}\n{exception}");
        }
    }
}

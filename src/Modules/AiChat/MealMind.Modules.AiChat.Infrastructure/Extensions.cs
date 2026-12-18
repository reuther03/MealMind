using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Application.Options;
using MealMind.Modules.AiChat.Infrastructure.Database;
using MealMind.Modules.AiChat.Infrastructure.Database.Repositories;
using MealMind.Modules.AiChat.Infrastructure.Database.Seeders;
using MealMind.Modules.AiChat.Infrastructure.Services;
using MealMind.Modules.AiChat.Infrastructure.Services.AIChatService;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Infrastructure.Postgres;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.Google;


namespace MealMind.Modules.AiChat.Infrastructure;

public static class Extensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddInfrastructure(IConfiguration configuration)
        {
            var options = new GeminiOptions();
            configuration.GetSection(GeminiOptions.SectionName).Bind(options);

            // Without this check a missing value would mean a limit of 0, so every AI call would be rejected.
            services.AddOptions<ConfigOptions>()
                .Bind(configuration.GetSection(ConfigOptions.SectionName))
                .Validate(x => x.DailyCallsLimit > 0, $"{ConfigOptions.SectionName}:dailyCallsLimit must be greater than 0.")
                .ValidateOnStart();

            services.AddPostgres<AiChatDbContext>(configuration)
                .AddScoped<IAiChatDbContext, AiChatDbContext>()
                .AddUnitOfWork<IUnitOfWork, UnitOfWork>()
                .AddScoped<IEmbeddingService, EmbeddingService>()
                .AddScoped<IChunkingService, ChunkingService>()
                .AddScoped<IAiChatService, AiChatService>()
                .AddScoped<IAiUsageLimiter, AiUsageLimiter>()
                .AddScoped<IConversationRepository, ConversationRepository>()
                .AddScoped<IDocumentRepository, DocumentRepository>()
                .AddScoped<IAiChatUserRepository, AiChatUserRepository>()
                .AddScoped<IImageAnalyzeRepository, ImageAnalyzeSessionRepository>()
                .AddTransient<IModuleSeeder, AiChatModuleSeeder>();

            // services.AddHostedService<DeleteImageAnalyzeJob>();

            services.AddSingleton<IChatCompletionService>(_ => new GoogleAIGeminiChatCompletionService(
                modelId: options.Model,
                apiKey: options.ApiKey
            ));

            // Register Chat Completion Service with OpenRouter
            // services.AddSingleton<IChatCompletionService>(sp => new OpenAIChatCompletionService(
            //     modelId: options.BaseModel,
            //     endpoint: new Uri(options.BaseUrl),
            //     apiKey: options.ApiKey));

            // Register Chat Completion Service with Google Gemini

            return services;
        }
    }
}

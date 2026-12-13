using MealMind.Modules.AiChat.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace MealMind.Modules.AiChat.Tests.Integration;

internal sealed class AiChatIntegrationHarness
{
    private static PostgreSqlContainer? _postgres;

    private readonly DbContextOptions<AiChatDbContext> _options;

    private AiChatIntegrationHarness(string serverConnectionString)
    {
        // Each test needs its own database because all users share the same Total row.
        var connectionString = new NpgsqlConnectionStringBuilder(serverConnectionString)
        {
            Database = $"aichat_{Guid.NewGuid():N}"
        };
        _options = new DbContextOptionsBuilder<AiChatDbContext>()
            .UseNpgsql(connectionString.ConnectionString, postgres => postgres.UseVector())
            .Options;
    }

    [Before(TestSession)]
    public static async Task StartPostgresAsync()
    {
        _postgres = new PostgreSqlBuilder("pgvector/pgvector:0.8.1-pg18-trixie")
            .WithCommand("-c", "max_connections=150")
            .Build();
        await _postgres.StartAsync();
    }

    [After(TestSession)]
    public static async Task StopPostgresAsync()
    {
        if (_postgres is not null)
            await _postgres.DisposeAsync();
    }

    public static async Task<AiChatIntegrationHarness> CreateAsync()
    {
        var harness = new AiChatIntegrationHarness(_postgres!.GetConnectionString());
        await using var dbContext = harness.CreateDbContext();
        await dbContext.Database.MigrateAsync();
        return harness;
    }

    public AiChatDbContext CreateDbContext() => new(_options);
}

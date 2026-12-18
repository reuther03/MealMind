using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Application.Features.Commands.CreateConversationCommand;
using MealMind.Modules.AiChat.Application.Features.Commands.DeleteConversationCommand;
using MealMind.Modules.AiChat.Application.Features.Queries.GetChatLimitsQuery;
using MealMind.Modules.AiChat.Application.Features.Queries.GetConversationsQuery;
using MealMind.Modules.AiChat.Application.Options;
using MealMind.Modules.AiChat.Domain.AiChatUser;
using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Modules.AiChat.Domain.Conversation;
using MealMind.Modules.AiChat.Domain.Rag;
using MealMind.Modules.AiChat.Infrastructure.Database;
using MealMind.Modules.AiChat.Infrastructure.Database.Repositories;
using MealMind.Modules.AiChat.Infrastructure.Services;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.AiChat;
using MealMind.Shared.Contracts.Pagination;
using MealMind.Shared.Contracts.Result;
using MealMind.Shared.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using Moq;
using Pgvector;

namespace MealMind.Modules.AiChat.Tests.Integration;

public sealed class ConversationTests
{
    private readonly UserId _userId = UserId.New();
    private AiChatIntegrationHarness _harness = null!;

    [Before(Test)]
    public async Task SetUpAsync()
    {
        _harness = await AiChatIntegrationHarness.CreateAsync();
        await using var dbContext = _harness.CreateDbContext();
        dbContext.AiChatUsers.Add(AiChatUser.Create(_userId));
        await dbContext.SaveChangesAsync();
    }

    [Test]
    public async Task DeleteRemovesOnlyChosenConversationWithItsMessages()
    {
        var deleted = await AddConversationAsync(_userId);
        var kept = await AddConversationAsync(_userId);

        var result = await DeleteAsync(_userId, deleted);

        await Assert.That(result.IsSuccess).IsTrue();
        await using var dbContext = _harness.CreateDbContext();
        var left = await dbContext.ChatConversations.Include(x => x.ChatMessages).AsNoTracking().SingleAsync();
        await Assert.That(left.Id).IsEqualTo(kept);
        await Assert.That(left.ChatMessages.Count).IsEqualTo(2);
        await Assert.That(await dbContext.Set<AiChatMessage>().CountAsync()).IsEqualTo(2);
    }

    [Test]
    public async Task DeleteOfAnotherUsersConversationReturnsNotFoundAndKeepsIt()
    {
        var conversationId = await AddConversationAsync(_userId);

        var result = await DeleteAsync(UserId.New(), conversationId);

        await Assert.That(result.StatusCode).IsEqualTo(404);
        await using var dbContext = _harness.CreateDbContext();
        await Assert.That(await dbContext.Set<AiChatMessage>().CountAsync()).IsEqualTo(2);
    }

    [Test]
    public async Task SecondDeleteReturnsNotFound()
    {
        var conversationId = await AddConversationAsync(_userId);

        var first = await DeleteAsync(_userId, conversationId);
        var second = await DeleteAsync(_userId, conversationId);

        await Assert.That(first.IsSuccess).IsTrue();
        await Assert.That(second.StatusCode).IsEqualTo(404);
    }

    [Test]
    public async Task DeleteFreesPlaceForNewConversation()
    {
        var conversationId = await AddConversationAsync(_userId);
        await AddConversationAsync(_userId);

        var rejected = await CreateConversationAsync();
        await DeleteAsync(_userId, conversationId);
        var accepted = await CreateConversationAsync();

        await Assert.That(rejected.Message).IsEqualTo("Active conversations limit exceeded.");
        await Assert.That(accepted.IsSuccess).IsTrue();
        await Assert.That(await GetLimitsAsync()).IsEqualTo(new ChatLimitsDto(2, 2, false));
    }

    [Test]
    public async Task ConcurrentDeletesFreeBothPlaces()
    {
        var first = await AddConversationAsync(_userId);
        var second = await AddConversationAsync(_userId);

        await Task.WhenAll(DeleteAsync(_userId, first), DeleteAsync(_userId, second));

        await Assert.That(await GetLimitsAsync()).IsEqualTo(new ChatLimitsDto(0, 2, true));
    }

    [Test]
    public async Task DeleteDoesNotGiveBackDailyMessages()
    {
        var created = await CreateConversationAsync();

        var result = await DeleteAsync(_userId, created.Value!.ConversationId!.Value);

        await Assert.That(result.IsSuccess).IsTrue();
        await using var dbContext = _harness.CreateDbContext();
        var chatUsage = await dbContext.AiUsages.AsNoTracking().SingleAsync(x => x.UserId == _userId.Value);
        await Assert.That(chatUsage.Kind).IsEqualTo(AiUsageKind.Chat);
        await Assert.That(chatUsage.Count).IsEqualTo(1);
    }

    [Test]
    public async Task ListIsSortedByLastUseAndCountsAllPages()
    {
        var start = DateTime.UtcNow.AddDays(1);
        // Added in mixed order, so the insertion order cannot pass for the right one.
        foreach (var day in new[] { 5, 11, 0, 8, 3, 10, 1, 7, 4, 9, 2, 6 })
            await AddConversationAsync(_userId, start.AddDays(day), $"Day {day}");
        await AddConversationAsync(UserId.New(), start.AddDays(20), "Another user");

        var firstPage = await GetPageAsync(1);
        var secondPage = await GetPageAsync(2);

        await Assert.That(firstPage.Items.Select(x => x.Title).SequenceEqual(Enumerable.Range(2, 10).Reverse().Select(x => $"Day {x}"))).IsTrue();
        await Assert.That(secondPage.Items.Select(x => x.Title).SequenceEqual(["Day 1", "Day 0"])).IsTrue();
        await Assert.That(firstPage.TotalCount).IsEqualTo(12);
        await Assert.That(firstPage.HasNext).IsTrue();
        await Assert.That(secondPage.TotalPages).IsEqualTo(2);
        await Assert.That(secondPage.HasNext).IsFalse();
    }

    private async Task<ConversationId> AddConversationAsync(UserId userId, DateTime? lastUsedAt = null, string title = "Title")
    {
        var conversation = Conversation.Create(userId);
        conversation.SetTitle(title);
        var question = AiChatMessage.Create(conversation.Id, AiChatRole.User, "Question", Guid.Empty);
        conversation.AddMessage(question);
        conversation.AddMessage(AiChatMessage.Create(conversation.Id, AiChatRole.Assistant, "Answer", question.Id));
        if (lastUsedAt is not null)
            conversation.SetLastUsedAt(lastUsedAt.Value);

        await using var dbContext = _harness.CreateDbContext();
        dbContext.ChatConversations.Add(conversation);
        await dbContext.SaveChangesAsync();
        return conversation.Id;
    }

    private async Task<Result<bool>> DeleteAsync(UserId userId, Guid conversationId)
    {
        await using var dbContext = _harness.CreateDbContext();
        return await new DeleteConversationCommand.Handler(new ConversationRepository(dbContext), LoggedIn(userId))
            .Handle(new DeleteConversationCommand(conversationId), CancellationToken.None);
    }

    private async Task<ChatLimitsDto> GetLimitsAsync()
    {
        await using var dbContext = _harness.CreateDbContext();
        var result = await new GetChatLimitsQuery.Handler(new AiChatUserRepository(dbContext), new ConversationRepository(dbContext), LoggedIn(_userId))
            .Handle(new GetChatLimitsQuery());
        return result.Value!;
    }

    private async Task<PaginatedList<ConversationDto>> GetPageAsync(int page)
    {
        await using var dbContext = _harness.CreateDbContext();
        var result = await new GetConversationsQuery.Handler(dbContext, LoggedIn(_userId)).Handle(new GetConversationsQuery(page));
        return result.Value!;
    }

    private async Task<Result<StructuredResponse>> CreateConversationAsync()
    {
        await using var dbContext = _harness.CreateDbContext();
        var embedding = new Vector(new float[1024]);
        var embeddingService = new Mock<IEmbeddingService>();
        embeddingService.Setup(x => x.GenerateQueryEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(embedding);
        var documentRepository = new Mock<IDocumentRepository>();
        documentRepository
            .Setup(x => x.GetRelevantDocumentsAsync(It.IsAny<IEnumerable<float>>(), It.IsAny<int>(), It.IsAny<double?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([RagDocument.Create("title", "content", embedding, 0, Guid.NewGuid())]);
        var aiChatService = new Mock<IAiChatService>();
        aiChatService
            .Setup(x => x.GenerateStructuredResponseAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<List<ChatMessageContent>>(),
                It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StructuredResponse { Title = "New chat" });
        var options = new ConfigOptions { MaxDistance = 0.68, DailyCallsLimit = 500 };
        var optionsSnapshot = new Mock<IOptionsSnapshot<ConfigOptions>>();
        optionsSnapshot.Setup(x => x.Value).Returns(options);

        return await new CreateConversationCommand.Handler(new ConversationRepository(dbContext), new AiChatUserRepository(dbContext),
                LoggedIn(_userId), documentRepository.Object, embeddingService.Object, optionsSnapshot.Object,
                new UnitOfWork(dbContext, Mock.Of<IPublisher>()), aiChatService.Object, new AiUsageLimiter(dbContext, Options.Create(options)))
            .Handle(new CreateConversationCommand("How much protein?"), CancellationToken.None);
    }

    private static TestUserService LoggedIn(UserId userId)
    {
        var userService = new TestUserService();
        userService.SetUser(userId);
        return userService;
    }
}

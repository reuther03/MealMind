using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Application.Features.Commands.CreateConversationCommand;
using MealMind.Modules.AiChat.Application.Options;
using MealMind.Modules.AiChat.Domain.AiChatUser;
using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Modules.AiChat.Domain.Conversation;
using MealMind.Modules.AiChat.Domain.Rag;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.AiChat;
using MealMind.Shared.Contracts.Result;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using Moq;
using Pgvector;

namespace MealMind.Modules.AiChat.Tests.Unit.Features;

public class CreateConversationCommandHandlerTest
{
    private readonly Mock<IConversationRepository> _conversationRepositoryMock = new();
    private readonly Mock<IDocumentRepository> _documentRepositoryMock = new();
    private readonly Mock<IAiChatService> _aiChatServiceMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly FakeAiUsageLimiter _aiUsageLimiter = new();
    private readonly AiChatUser _aiUser = AiChatUser.Create(UserId.New());
    private readonly CreateConversationCommand.Handler _handler;

    public CreateConversationCommandHandlerTest()
    {
        var userServiceMock = new Mock<IUserService>();
        userServiceMock.Setup(x => x.UserId).Returns(_aiUser.Id);

        var aiChatUserRepositoryMock = new Mock<IAiChatUserRepository>();
        aiChatUserRepositoryMock
            .Setup(x => x.GetByUserIdAsync(_aiUser.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_aiUser);

        var embedding = new Vector(new float[768]);
        var embeddingServiceMock = new Mock<IEmbeddingService>();
        embeddingServiceMock
            .Setup(x => x.GenerateQueryEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(embedding);

        var configOptionsMock = new Mock<IOptionsSnapshot<ConfigOptions>>();
        configOptionsMock.Setup(x => x.Value).Returns(new ConfigOptions { MaxDistance = 0.68 });

        SetupDocuments(RagDocument.Create("title", "some content", embedding, 0, Guid.NewGuid()));
        _unitOfWorkMock.Setup(x => x.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Result.Ok());

        _handler = new CreateConversationCommand.Handler(
            _conversationRepositoryMock.Object,
            aiChatUserRepositoryMock.Object,
            userServiceMock.Object,
            _documentRepositoryMock.Object,
            embeddingServiceMock.Object,
            configOptionsMock.Object,
            _unitOfWorkMock.Object,
            _aiChatServiceMock.Object,
            _aiUsageLimiter);
    }

    [Test]
    public async Task Handle_HappyPath_ShouldTakeChatPlaceAndCreateConversation()
    {
        SetupAiCall().ReturnsAsync(new StructuredResponse { Title = "Zboża", Paragraphs = ["Jedz kaszę."], KeyPoints = ["Kasza"] });

        var result = await _handler.Handle(new CreateConversationCommand("How much protein?"), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(_aiUsageLimiter.Calls).IsEquivalentTo([(_aiUser.Id, SubscriptionTier.Free, AiUsageKind.Chat)]);
        // The service adds the question itself, so a history with it would be paid for twice.
        _aiChatServiceMock.Verify(x => x.GenerateStructuredResponseAsync("How much protein?", It.IsAny<string>(),
            It.Is<List<ChatMessageContent>>(history => history.Count == 0), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Once);
        _conversationRepositoryMock.Verify(x => x.AddAsync(
            It.Is<Conversation>(conversation => conversation.ChatMessages.Last().Content.Contains("ż")),
            It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Handle_WhenDailyLimitReached_ShouldNotCallAiNorUseUpConversation()
    {
        _aiUsageLimiter.LimitReached = true;

        var result = await _handler.Handle(new CreateConversationCommand("How much protein?"), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.Message).IsEqualTo(FakeAiUsageLimiter.LimitMessage);
        _aiChatServiceMock.VerifyNoOtherCalls();
        AssertNothingSaved();
    }

    [Test]
    public async Task Handle_WhenConversationsLimitReached_ShouldNotTakePlaceInDailyLimit()
    {
        _conversationRepositoryMock
            .Setup(x => x.CountAsync(_aiUser.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_aiUser.ConversationsLimit);

        var result = await _handler.Handle(new CreateConversationCommand("How much protein?"), CancellationToken.None);

        await Assert.That(result.Message).IsEqualTo("Active conversations limit exceeded.");
        await Assert.That(_aiUsageLimiter.Calls).IsEmpty();
        AssertNothingSaved();
    }

    [Test]
    public async Task Handle_WhenAiCallFails_ShouldNotUseUpConversation()
    {
        SetupAiCall().ThrowsAsync(new InvalidOperationException());

        await Assert.That(async () => await _handler.Handle(new CreateConversationCommand("How much protein?"), CancellationToken.None))
            .Throws<InvalidOperationException>();

        AssertNothingSaved();
    }

    [Test]
    public async Task Handle_WhenNoRelevantDocuments_ShouldUseGeneralKnowledgeAndCountOneCall()
    {
        SetupDocuments();
        var command = new CreateConversationCommand("najlepsze zrodlo bialka");
        _aiChatServiceMock
            .Setup(x => x.GenerateStructuredResponseAsync(command.Prompt, null, It.IsAny<List<ChatMessageContent>>(),
                _aiUser.ResponseTokensLimit, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StructuredResponse { Title = "Źródła białka" });

        var result = await _handler.Handle(command, CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value!.Title).IsEqualTo("Źródła białka");
        await Assert.That(_aiUsageLimiter.Calls).IsEquivalentTo([(_aiUser.Id, _aiUser.Tier, AiUsageKind.Chat)]);
        _unitOfWorkMock.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private void SetupDocuments(params RagDocument[] documents)
        => _documentRepositoryMock
            .Setup(x => x.GetRelevantDocumentsAsync(It.IsAny<IEnumerable<float>>(), It.IsAny<int>(), It.IsAny<double?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(documents.ToList());

    private Moq.Language.Flow.ISetup<IAiChatService, Task<StructuredResponse>> SetupAiCall()
        => _aiChatServiceMock.Setup(x => x.GenerateStructuredResponseAsync(It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<List<ChatMessageContent>>(), _aiUser.ResponseTokensLimit, It.IsAny<CancellationToken>()));

    private void AssertNothingSaved()
    {
        _conversationRepositoryMock.Verify(x => x.AddAsync(It.IsAny<Conversation>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWorkMock.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}

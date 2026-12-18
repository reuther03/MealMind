using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Application.Features.Commands.GetChatResponseCommand;
using MealMind.Modules.AiChat.Domain.AiChatUser;
using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Modules.AiChat.Domain.Conversation;
using MealMind.Modules.AiChat.Domain.Rag;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.AiChat;
using MealMind.Shared.Contracts.Result;
using Microsoft.SemanticKernel;
using Moq;
using Pgvector;

namespace MealMind.Modules.AiChat.Tests.Unit.Features;

public class GetChatResponseCommandHandlerTest
{
    private readonly Mock<IConversationRepository> _conversationRepositoryMock = new();
    private readonly Mock<IDocumentRepository> _documentRepositoryMock = new();
    private readonly Mock<IAiChatService> _aiChatServiceMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly FakeAiUsageLimiter _aiUsageLimiter = new();
    private readonly AiChatUser _aiUser = AiChatUser.Create(UserId.New());
    private readonly Conversation _conversation;
    private readonly GetChatResponseCommand _command;
    private readonly GetChatResponseCommand.Handler _handler;

    public GetChatResponseCommandHandlerTest()
    {
        _aiUser.ChangeTier(SubscriptionTier.Standard);
        _conversation = Conversation.Create(_aiUser.Id);
        _conversation.AddMessage(AiChatMessage.Create(_conversation.Id, AiChatRole.Assistant, "How can I help?", Guid.Empty));
        _command = new GetChatResponseCommand(_conversation.Id, "How much protein?");

        var userServiceMock = new Mock<IUserService>();
        userServiceMock.Setup(x => x.UserId).Returns(_aiUser.Id);

        var aiChatUserRepositoryMock = new Mock<IAiChatUserRepository>();
        aiChatUserRepositoryMock
            .Setup(x => x.GetByUserIdAsync(_aiUser.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_aiUser);

        _conversationRepositoryMock
            .Setup(x => x.GetByIdAsync(_aiUser.Id, _conversation.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_conversation);

        var embedding = new Vector(new float[768]);
        var embeddingServiceMock = new Mock<IEmbeddingService>();
        embeddingServiceMock
            .Setup(x => x.GenerateQueryEmbeddingAsync(_command.Prompt, It.IsAny<CancellationToken>()))
            .ReturnsAsync(embedding);

        SetupDocuments(RagDocument.Create("title", "protein content", embedding, 0, Guid.NewGuid()));
        _unitOfWorkMock.Setup(x => x.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Result.Ok());

        _handler = new GetChatResponseCommand.Handler(_conversationRepositoryMock.Object, _documentRepositoryMock.Object,
            aiChatUserRepositoryMock.Object, userServiceMock.Object, embeddingServiceMock.Object, _aiChatServiceMock.Object,
            _unitOfWorkMock.Object, _aiUsageLimiter);
    }

    [Test]
    public async Task Handle_HappyPath_ShouldSendTrimmedHistoryAndSaveMessages()
    {
        ConversationHistoryTest.AddExchange(_conversation, ConversationHistoryTest.Words(2010), "Old answer");
        ConversationHistoryTest.AddExchange(_conversation, "Latest question", "Latest answer");

        _aiChatServiceMock
            .Setup(x => x.GenerateStructuredResponseAsync(_command.Prompt, "Content: protein content",
                It.Is<List<ChatMessageContent>>(messages => messages.Select(x => x.Content)
                    .SequenceEqual(new[] { "Latest question", "Latest answer" })),
                _aiUser.ResponseTokensLimit, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StructuredResponse { Title = "Zboża" });

        var result = await _handler.Handle(_command, CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value!.ConversationId).IsEqualTo(_conversation.Id.Value);
        await Assert.That(_aiUsageLimiter.Calls).IsEquivalentTo([(_aiUser.Id, SubscriptionTier.Standard, AiUsageKind.Chat)]);
        await Assert.That(_conversation.ChatMessages.Count).IsEqualTo(7);
        await Assert.That(_conversation.ChatMessages[^1].Content.Contains("ż")).IsTrue();
        _unitOfWorkMock.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Handle_WhenDailyLimitReached_ShouldNotCallAiOrSaveConversation()
    {
        _aiUsageLimiter.LimitReached = true;

        var result = await _handler.Handle(_command, CancellationToken.None);

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.StatusCode).IsEqualTo(400);
        await Assert.That(result.Message).IsEqualTo(FakeAiUsageLimiter.LimitMessage);
        await Assert.That(_aiUsageLimiter.Calls).IsEquivalentTo([(_aiUser.Id, SubscriptionTier.Standard, AiUsageKind.Chat)]);
        await AssertNothingSavedAsync();
    }

    [Test]
    public async Task Handle_WhenNoRelevantDocuments_ShouldUseGeneralKnowledgeAndCountOneCall()
    {
        SetupDocuments();
        var command = _command;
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

    private async Task AssertNothingSavedAsync()
    {
        _aiChatServiceMock.VerifyNoOtherCalls();
        await Assert.That(_conversation.ChatMessages.Count).IsEqualTo(1);
        _conversationRepositoryMock.Verify(x => x.GetByIdAsync(_aiUser.Id, _conversation.Id, It.IsAny<CancellationToken>()), Times.Once);
        _conversationRepositoryMock.VerifyNoOtherCalls();
        _unitOfWorkMock.VerifyNoOtherCalls();
    }
}

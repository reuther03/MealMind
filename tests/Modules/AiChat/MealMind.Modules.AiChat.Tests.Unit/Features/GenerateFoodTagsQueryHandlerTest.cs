using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Application.Features.Queries.GenerateFoodTagsQuery;
using MealMind.Modules.AiChat.Domain.AiChatUser;
using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Abstractions.Messaging.AiChat;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.AiChat;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MealMind.Modules.AiChat.Tests.Unit.Features;

public class GenerateFoodTagsQueryHandlerTest
{
    private readonly Mock<IUserService> _userServiceMock = new();
    private readonly Mock<IAiChatUserRepository> _aiChatUserRepositoryMock = new();
    private readonly Mock<IAiChatService> _aiChatServiceMock = new();
    private readonly FakeAiUsageLimiter _aiUsageLimiter = new();
    private readonly AiChatUser _aiUser = AiChatUser.Create(UserId.New());
    private readonly GenerateFoodTagsQuery _query = new("Apple", null);
    private readonly GenerateFoodTagsQueryHandler _handler;

    public GenerateFoodTagsQueryHandlerTest()
    {
        _aiUser.ChangeTier(SubscriptionTier.Standard);
        _userServiceMock.Setup(x => x.UserId).Returns(_aiUser.Id);
        _aiChatUserRepositoryMock
            .Setup(x => x.GetByUserIdAsync(_aiUser.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_aiUser);

        _handler = new GenerateFoodTagsQueryHandler(_aiChatServiceMock.Object, _userServiceMock.Object,
            _aiChatUserRepositoryMock.Object, _aiUsageLimiter, NullLogger<GenerateFoodTagsQueryHandler>.Instance);
    }

    [Test]
    public async Task Handle_HappyPath_ShouldTakeFoodTagsPlaceAndReturnTags()
    {
        var tags = new FoodTagsResult(["Fruit"], ["Vegan"]);
        _aiChatServiceMock
            .Setup(x => x.GenerateFoodTagsAsync(_query.ProductName, _query.Brand, It.IsAny<CancellationToken>()))
            .ReturnsAsync(tags);

        var result = await _handler.Handle(_query, CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value).IsEqualTo(tags);
        await Assert.That(_aiUsageLimiter.Calls).IsEquivalentTo([(_aiUser.Id, SubscriptionTier.Standard, AiUsageKind.FoodTags)]);
    }

    [Test]
    public async Task Handle_WhenDailyLimitReached_ShouldNotCallAiOrWriteToRepository()
    {
        _aiUsageLimiter.LimitReached = true;

        var result = await _handler.Handle(_query, CancellationToken.None);

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.StatusCode).IsEqualTo(400);
        await Assert.That(result.Message).IsEqualTo(FakeAiUsageLimiter.LimitMessage);
        await Assert.That(_aiUsageLimiter.Calls).IsEquivalentTo([(_aiUser.Id, SubscriptionTier.Standard, AiUsageKind.FoodTags)]);
        _aiChatUserRepositoryMock.Verify(x => x.GetByUserIdAsync(_aiUser.Id, It.IsAny<CancellationToken>()), Times.Once);
        _aiChatUserRepositoryMock.VerifyNoOtherCalls();
        _aiChatServiceMock.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Handle_WhenUserIsNotAuthenticated_ShouldNotCallLimiterOrAi()
    {
        _userServiceMock.Setup(x => x.UserId).Returns((UserId?)null);

        var result = await _handler.Handle(_query, CancellationToken.None);

        await Assert.That(result.StatusCode).IsEqualTo(401);
        await Assert.That(_aiUsageLimiter.Calls).IsEmpty();
        _aiChatUserRepositoryMock.VerifyNoOtherCalls();
        _aiChatServiceMock.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Handle_WhenAiChatUserNotFound_ShouldNotCallLimiterOrAi()
    {
        _aiChatUserRepositoryMock
            .Setup(x => x.GetByUserIdAsync(_aiUser.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((AiChatUser?)null);

        var result = await _handler.Handle(_query, CancellationToken.None);

        await Assert.That(result.StatusCode).IsEqualTo(404);
        await Assert.That(_aiUsageLimiter.Calls).IsEmpty();
        _aiChatServiceMock.VerifyNoOtherCalls();
    }
}

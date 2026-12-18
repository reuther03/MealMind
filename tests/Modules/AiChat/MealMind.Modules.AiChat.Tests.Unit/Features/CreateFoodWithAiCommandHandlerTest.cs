using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Application.Features;
using MealMind.Modules.AiChat.Application.Features.Commands.CreateFoodWithAiCommand;
using MealMind.Modules.AiChat.Domain.AiChatUser;
using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.Nutrition;
using MealMind.Shared.Contracts.Result;
using MealMind.Shared.Events.AiChat;
using Moq;

namespace MealMind.Modules.AiChat.Tests.Unit.Features;

public class CreateFoodWithAiCommandHandlerTest
{
    private readonly Mock<IAiChatUserRepository> _aiChatUserRepositoryMock = new();
    private readonly Mock<IAiChatService> _aiChatServiceMock = new();
    private readonly Mock<IOutboxService> _outboxServiceMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly FakeAiUsageLimiter _aiUsageLimiter = new();
    private readonly AiChatUser _aiUser = AiChatUser.Create(UserId.New());
    private readonly CreateFoodWithAiCommand _command = new("Grilled chicken", null);
    private readonly CreateFoodWithAiCommand.Handler _handler;

    public CreateFoodWithAiCommandHandlerTest()
    {
        _aiUser.ChangeTier(SubscriptionTier.Premium);

        var userServiceMock = new Mock<IUserService>();
        userServiceMock.Setup(x => x.UserId).Returns(_aiUser.Id);

        _aiChatUserRepositoryMock
            .Setup(x => x.GetByUserIdAsync(_aiUser.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_aiUser);

        _unitOfWorkMock.Setup(x => x.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Result.Ok());
        _handler = new CreateFoodWithAiCommand.Handler(_aiChatUserRepositoryMock.Object, _aiChatServiceMock.Object,
            userServiceMock.Object, _unitOfWorkMock.Object, _outboxServiceMock.Object, _aiUsageLimiter);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Handle_HappyPath_ShouldTakeFoodCreationPlaceAndSaveEvent(bool attachEmptyFile)
    {
        var command = attachEmptyFile ? _command with { ImageFile = TestImage.FromBytes([]) } : _command;
        _aiChatServiceMock
            .Setup(x => x.CreateFoodFromPromptAsync(command.FoodPrompt, command.ImageFile, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FoodDto { Name = "Chicken breast", NutritionPer100G = new NutrimentsPer100GDto() });

        var result = await _handler.Handle(command, CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(_aiUsageLimiter.Calls).IsEquivalentTo([(_aiUser.Id, SubscriptionTier.Premium, AiUsageKind.FoodCreation)]);
        _outboxServiceMock.Verify(x => x.SaveAsync(It.Is<FoodCreatedEvent>(e =>
            e.Food.Id == result.Value && e.Food.Name == "Chicken breast" && e.Food.CreatedBy == _aiUser.Id.Value),
            It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Handle_WhenDailyLimitReached_ShouldNotCallAiOrSaveEvent()
    {
        _aiUsageLimiter.LimitReached = true;

        var result = await _handler.Handle(_command, CancellationToken.None);

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.StatusCode).IsEqualTo(400);
        await Assert.That(result.Message).IsEqualTo(FakeAiUsageLimiter.LimitMessage);
        await Assert.That(_aiUsageLimiter.Calls).IsEquivalentTo([(_aiUser.Id, SubscriptionTier.Premium, AiUsageKind.FoodCreation)]);
        _aiChatUserRepositoryMock.Verify(x => x.GetByUserIdAsync(_aiUser.Id, It.IsAny<CancellationToken>()), Times.Once);
        _aiChatUserRepositoryMock.VerifyNoOtherCalls();
        _aiChatServiceMock.VerifyNoOtherCalls();
        _outboxServiceMock.VerifyNoOtherCalls();
        _unitOfWorkMock.VerifyNoOtherCalls();
    }

    [Test]
    [Arguments(6, "Image must be a JPEG or PNG.")]
    [Arguments(ImageUpload.MaxImageBytes + 1, "Image must be 8 MB or smaller.")]
    public async Task Handle_WhenImageIsInvalid_ShouldRejectBeforeCallingLimiter(int length, string message)
    {
        var bytes = new byte[length];
        "GIF89a"u8.CopyTo(bytes);
        await AssertRejectedAsync(_command with { ImageFile = TestImage.FromBytes(bytes) }, message);
    }

    [Test]
    public Task Handle_WhenPromptExceedsTokenLimit_ShouldRejectBeforeCallingLimiter()
        => AssertRejectedAsync(_command with { FoodPrompt = string.Concat(Enumerable.Repeat(" x", 1001)) },
            "Prompt exceeds the token limit.");

    [Test]
    [Arguments("")]
    [Arguments(" \t")]
    public Task Handle_WhenPromptIsBlank_ShouldRejectBeforeCallingLimiter(string prompt)
        => AssertRejectedAsync(_command with { FoodPrompt = prompt }, "A food description is required.");

    private async Task AssertRejectedAsync(CreateFoodWithAiCommand command, string message)
    {
        var result = await _handler.Handle(command, CancellationToken.None);

        await Assert.That(result.StatusCode).IsEqualTo(400);
        await Assert.That(result.Message).IsEqualTo(message);
        await Assert.That(_aiUsageLimiter.Calls).IsEmpty();
        _aiChatServiceMock.VerifyNoOtherCalls();
        _outboxServiceMock.VerifyNoOtherCalls();
        _unitOfWorkMock.VerifyNoOtherCalls();
    }
}

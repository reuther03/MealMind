using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Application.Features;
using MealMind.Modules.AiChat.Application.Features.Commands.GetCaloriesFromImageCommand;
using MealMind.Modules.AiChat.Application.Features.Payloads;
using MealMind.Modules.AiChat.Domain.AiChatUser;
using MealMind.Modules.AiChat.Domain.AiUsage;
using MealMind.Modules.AiChat.Domain.ImageAnalyze;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Result;
using Microsoft.AspNetCore.Http;
using Moq;

namespace MealMind.Modules.AiChat.Tests.Unit.Features;

public class GetCaloriesFromImageCommandHandlerTest
{
    private readonly Mock<IImageAnalyzeRepository> _imageAnalyzeRepositoryMock = new();
    private readonly Mock<IAiChatService> _aiChatServiceMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly FakeAiUsageLimiter _aiUsageLimiter = new();
    private readonly AiChatUser _aiUser = AiChatUser.Create(UserId.New());
    private readonly IFormFile _image = TestImage.Jpeg();
    private readonly GetCaloriesFromImageCommand.Handler _handler;

    public GetCaloriesFromImageCommandHandlerTest()
    {
        _aiUser.ChangeTier(SubscriptionTier.Standard);

        var userServiceMock = new Mock<IUserService>();
        userServiceMock.Setup(x => x.UserId).Returns(_aiUser.Id);

        var aiChatUserRepositoryMock = new Mock<IAiChatUserRepository>();
        aiChatUserRepositoryMock
            .Setup(x => x.GetByUserIdAsync(_aiUser.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_aiUser);

        _unitOfWorkMock.Setup(x => x.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Result.Ok());
        _handler = new GetCaloriesFromImageCommand.Handler(aiChatUserRepositoryMock.Object, _imageAnalyzeRepositoryMock.Object,
            _aiChatServiceMock.Object, userServiceMock.Object, _unitOfWorkMock.Object, _aiUsageLimiter);
    }

    [Test]
    public async Task Handle_WhenFirstAnalysis_ShouldTakeImageAnalysisPlaceAndSaveSession()
    {
        const string prompt = "Grilled chicken";
        SetupAiResponse(prompt);

        var result = await _handler.Handle(new GetCaloriesFromImageCommand(null, prompt, _image), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value!.CorrectionId).IsNull();
        await Assert.That(_aiUsageLimiter.Calls).IsEquivalentTo([(_aiUser.Id, SubscriptionTier.Standard, AiUsageKind.ImageAnalysis)]);
        _imageAnalyzeRepositoryMock.Verify(x => x.AddAsync(
            It.Is<ImageAnalyzeSession>(session => session.Id.Value == result.Value.SessionId && session.UserId == _aiUser.Id),
            It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Handle_WhenCorrection_ShouldTakeImageAnalysisPlaceAndSaveCorrection()
    {
        var session = SetupSession();
        const string prompt = "It also has rice";
        SetupAiResponse(prompt);

        var result = await _handler.Handle(new GetCaloriesFromImageCommand(session.Id, prompt, _image), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value!.SessionId).IsEqualTo(session.Id.Value);
        await Assert.That(session.Corrections.Count).IsEqualTo(1);
        await Assert.That(result.Value.CorrectionId).IsEqualTo(session.Corrections[0].Id);
        await Assert.That(_aiUsageLimiter.Calls).IsEquivalentTo([(_aiUser.Id, SubscriptionTier.Standard, AiUsageKind.ImageAnalysis)]);
        _unitOfWorkMock.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Handle_WhenDailyLimitReached_ShouldNotCallAiOrSaveAnalysis(bool isCorrection)
    {
        var session = isCorrection ? SetupSession() : null;
        _aiUsageLimiter.LimitReached = true;

        var result = await _handler.Handle(new GetCaloriesFromImageCommand(session?.Id.Value, "Grilled chicken", _image),
            CancellationToken.None);

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.StatusCode).IsEqualTo(400);
        await Assert.That(result.Message).IsEqualTo(FakeAiUsageLimiter.LimitMessage);
        await Assert.That(_aiUsageLimiter.Calls).IsEquivalentTo([(_aiUser.Id, SubscriptionTier.Standard, AiUsageKind.ImageAnalysis)]);
        if (session is not null)
        {
            await Assert.That(session.Corrections).IsEmpty();
            _imageAnalyzeRepositoryMock.Verify(x => x.GetByIdAsync(session.Id, _aiUser.Id, It.IsAny<CancellationToken>()), Times.Once);
        }

        AssertNothingSaved();
    }

    [Test]
    public async Task Handle_WhenSessionCorrectionLimitReached_ShouldSkipLimiterAndAi()
    {
        var session = SetupSession();
        for (var i = 0; i < _aiUser.ImageAnalysisCorrectionPromptLimit; i++)
            session.AddCorrection(CreateAnalysis());

        var result = await _handler.Handle(new GetCaloriesFromImageCommand(session.Id, "It also has rice", _image),
            CancellationToken.None);

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.StatusCode).IsEqualTo(400);
        await Assert.That(result.Message).IsEqualTo("You have reached the maximum number of corrections for this session.");
        await Assert.That(_aiUsageLimiter.Calls).IsEmpty();
        await Assert.That(session.Corrections.Count).IsEqualTo(_aiUser.ImageAnalysisCorrectionPromptLimit);
        _imageAnalyzeRepositoryMock.Verify(x => x.GetByIdAsync(session.Id, _aiUser.Id, It.IsAny<CancellationToken>()), Times.Once);
        AssertNothingSaved();
    }

    [Test]
    [Arguments(0, "Image is empty.")]
    [Arguments(6, "Image must be a JPEG or PNG.")]
    [Arguments(ImageUpload.MaxImageBytes + 1, "Image must be 8 MB or smaller.")]
    public async Task Handle_WhenImageIsInvalid_ShouldRejectBeforeCallingLimiter(int length, string message)
    {
        var bytes = new byte[length];
        if (length >= 6)
            "GIF89a"u8.CopyTo(bytes);

        var result = await _handler.Handle(new GetCaloriesFromImageCommand(null, null, TestImage.FromBytes(bytes)),
            CancellationToken.None);

        await Assert.That(result.StatusCode).IsEqualTo(400);
        await Assert.That(result.Message).IsEqualTo(message);
        await Assert.That(_aiUsageLimiter.Calls).IsEmpty();
        AssertNothingSaved();
    }

    [Test]
    [Arguments(501, "Prompt exceeds the token limit.")]
    [Arguments(1001, "Prompt must be 2000 characters or fewer.")]
    public async Task Handle_WhenPromptIsTooLong_ShouldRejectBeforeCallingLimiter(int words, string message)
    {
        var prompt = string.Concat(Enumerable.Repeat(" x", words));
        var result = await _handler.Handle(new GetCaloriesFromImageCommand(null, prompt, _image), CancellationToken.None);

        await Assert.That(result.StatusCode).IsEqualTo(400);
        await Assert.That(result.Message).IsEqualTo(message);
        await Assert.That(_aiUsageLimiter.Calls).IsEmpty();
        AssertNothingSaved();
    }

    private void SetupAiResponse(string prompt)
        => _aiChatServiceMock
            .Setup(x => x.AnalyzeImageWithPromptAsync(prompt, _image, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AnalyzedImageStructuredResponse { FoodName = "Grilled chicken" });

    private ImageAnalyzeSession SetupSession()
    {
        var session = ImageAnalyzeSession.Create(_aiUser.Id, CreateAnalysis());
        _imageAnalyzeRepositoryMock
            .Setup(x => x.GetByIdAsync(session.Id, _aiUser.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);
        return session;
    }

    private static ImageAnalyze CreateAnalysis()
        => ImageAnalyze.Create(null, "Grilled chicken", null, null, [1], 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private void AssertNothingSaved()
    {
        _aiChatServiceMock.VerifyNoOtherCalls();
        _imageAnalyzeRepositoryMock.VerifyNoOtherCalls();
        _unitOfWorkMock.VerifyNoOtherCalls();
    }
}

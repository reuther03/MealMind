using MealMind.Modules.Nutrition.Application.Abstractions;
using MealMind.Modules.Nutrition.Application.Abstractions.Database;
using MealMind.Modules.Nutrition.Application.Events.Integration;
using MealMind.Modules.Nutrition.Domain.Food;
using MealMind.Modules.Nutrition.Domain.Tracking;
using MealMind.Modules.Nutrition.Domain.UserProfile;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Contracts.Result;
using MealMind.Shared.Events.AiChat;
using Moq;

namespace MealMind.Modules.Nutrition.Tests.Unit.Events;

public class ImageAnalyzeCreatedEventTest
{
    private readonly Mock<IDailyLogRepository> _dailyLogRepository;
    private readonly Mock<IUserProfileRepository> _userProfileRepository;
    private readonly Mock<IUnitOfWork> _unitOfWork;

    public ImageAnalyzeCreatedEventTest()
    {
        _dailyLogRepository = new Mock<IDailyLogRepository>();
        _userProfileRepository = new Mock<IUserProfileRepository>();
        _unitOfWork = new Mock<IUnitOfWork>();
        _unitOfWork.Setup(x => x.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Result.Ok());
    }

    private ImageAnalyzeCreatedEventHandler CreateHandler()
        => new(_dailyLogRepository.Object, _userProfileRepository.Object, _unitOfWork.Object,
            Mock.Of<Microsoft.Extensions.Logging.ILogger<ImageAnalyzeCreatedEventHandler>>());

    private static ImageAnalyzeCreatedEvent CreateEvent(UserId userId, DateOnly date, int mealType)
        => new(userId, "Test Food", 100m, 200m, 10m, 20m, 5m, date, mealType);

    [Test]
    public async Task Handle_ValidData_ShouldCreateImageAnalyze()
    {
        var userId = UserId.New();
        var dailyLogDate = DateOnly.FromDateTime(DateTime.UtcNow);

        var dailyLog = DailyLog.Create(dailyLogDate, null, 3000, userId);
        var meal = Meal.Initialize(MealType.Lunch, userId);
        dailyLog.AddMeal(meal);

        _dailyLogRepository.Setup(x => x.GetByDateAsync(dailyLogDate, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dailyLog);

        await CreateHandler().Handle(CreateEvent(userId, dailyLogDate, (int)MealType.Lunch), CancellationToken.None);

        await Assert.That(meal.Foods.Count).IsEqualTo(1);
        var entry = meal.Foods.Single();
        // Name normalizes casing ("Test food").
        await Assert.That(entry.FoodName.Value.ToLowerInvariant()).IsEqualTo("test food");
        await Assert.That(entry.QuantityInGrams).IsEqualTo(100m);
        await Assert.That(entry.TotalCalories).IsEqualTo(200m);
        await Assert.That(entry.TotalProteins).IsEqualTo(10m);
        await Assert.That(entry.TotalCarbohydrates).IsEqualTo(20m);
        await Assert.That(entry.TotalFats).IsEqualTo(5m);
        _dailyLogRepository.Verify(x => x.AddAsync(It.IsAny<DailyLog>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Handle_MealTypeNotInLog_ShouldNotCommit()
    {
        var userId = UserId.New();
        var dailyLogDate = DateOnly.FromDateTime(DateTime.UtcNow);

        var dailyLog = DailyLog.Create(dailyLogDate, null, 3000, userId);
        dailyLog.AddMeal(Meal.Initialize(MealType.Lunch, userId));

        _dailyLogRepository.Setup(x => x.GetByDateAsync(dailyLogDate, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dailyLog);

        await CreateHandler().Handle(CreateEvent(userId, dailyLogDate, (int)MealType.Dinner), CancellationToken.None);

        _unitOfWork.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Handle_CommitFails_ShouldThrowSoOutboxRetries()
    {
        var userId = UserId.New();
        var dailyLogDate = DateOnly.FromDateTime(DateTime.UtcNow);

        var dailyLog = DailyLog.Create(dailyLogDate, null, 3000, userId);
        dailyLog.AddMeal(Meal.Initialize(MealType.Lunch, userId));

        _dailyLogRepository.Setup(x => x.GetByDateAsync(dailyLogDate, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dailyLog);
        _unitOfWork.Setup(x => x.CommitAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.InternalServerError("db down"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler().Handle(CreateEvent(userId, dailyLogDate, (int)MealType.Lunch), CancellationToken.None));
    }

    [Test]
    public async Task Handle_DailyLogNotFound_ShouldCreateDailyLogWithEntry()
    {
        var userId = UserId.New();
        var dailyLogDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-200);

        _dailyLogRepository.Setup(x => x.GetByDateAsync(dailyLogDate, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((DailyLog?)null);
        _userProfileRepository.Setup(x => x.GetWithIncludesByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(UserProfile.Create(userId, "Test User", "test@test.com", SubscriptionTier.Free));

        DailyLog? added = null;
        _dailyLogRepository.Setup(x => x.AddAsync(It.IsAny<DailyLog>(), It.IsAny<CancellationToken>()))
            .Callback<DailyLog, CancellationToken>((log, _) => added = log)
            .Returns(Task.CompletedTask);

        await CreateHandler().Handle(CreateEvent(userId, dailyLogDate, (int)MealType.Dinner), CancellationToken.None);

        await Assert.That(added).IsNotNull();
        await Assert.That(added!.CurrentDate).IsEqualTo(dailyLogDate);
        await Assert.That(added.Meals.Single(m => m.MealType == MealType.Dinner).Foods.Count).IsEqualTo(1);
        _unitOfWork.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Handle_DailyLogAndProfileNotFound_ShouldNotCommit()
    {
        var userId = UserId.New();
        var dailyLogDate = DateOnly.FromDateTime(DateTime.UtcNow);

        _dailyLogRepository.Setup(x => x.GetByDateAsync(dailyLogDate, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((DailyLog?)null);
        _userProfileRepository.Setup(x => x.GetWithIncludesByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserProfile?)null);

        await CreateHandler().Handle(CreateEvent(userId, dailyLogDate, (int)MealType.Lunch), CancellationToken.None);

        _dailyLogRepository.Verify(x => x.AddAsync(It.IsAny<DailyLog>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}

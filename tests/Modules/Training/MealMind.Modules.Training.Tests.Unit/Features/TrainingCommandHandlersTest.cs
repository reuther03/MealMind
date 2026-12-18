using MealMind.Modules.Training.Application.Abstractions.Database;
using MealMind.Modules.Training.Application.Features.Commands.AddExerciseCommand;
using MealMind.Modules.Training.Application.Features.Commands.CreatePlanCommand;
using MealMind.Modules.Training.Application.Features.Commands.EndTrainingSessionCommand;
using MealMind.Modules.Training.Application.Features.Commands.StartTrainingSessionCommand;
using MealMind.Modules.Training.Domain.TrainingPlan;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.Training;
using Moq;

namespace MealMind.Modules.Training.Tests.Unit.Features;

public class TrainingCommandHandlersTest
{
    private readonly Mock<ITrainingPlanRepository> _planRepositoryMock = new();
    private readonly Mock<IExerciseRepository> _exerciseRepositoryMock = new();
    private readonly Mock<ISessionComparisonService> _comparisonServiceMock = new();
    private readonly Mock<IUserService> _userServiceMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly UserId _userId = UserId.New();

    public TrainingCommandHandlersTest()
    {
        _userServiceMock.Setup(x => x.UserId).Returns(_userId);
    }

    private void SetupPlan(TrainingPlan? plan)
        => _planRepositoryMock
            .Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(plan);

    // ---------- CreatePlan ----------

    [Test]
    public async Task CreatePlan_ShouldPersistPlanForCurrentUserAndCommit()
    {
        TrainingPlan? added = null;
        _planRepositoryMock
            .Setup(x => x.AddAsync(It.IsAny<TrainingPlan>(), It.IsAny<CancellationToken>()))
            .Callback<TrainingPlan, CancellationToken>((plan, _) => added = plan);

        var handler = new CreatePlanCommand.Handler(_planRepositoryMock.Object, _userServiceMock.Object, _unitOfWorkMock.Object);

        var result = await handler.Handle(new CreatePlanCommand("Leg day", DayOfWeek.Wednesday), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(added).IsNotNull();
        await Assert.That(result.Value).IsEqualTo(added!.Id.Value);
        await Assert.That(added.UserId).IsEqualTo(_userId);
        _unitOfWorkMock.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---------- StartTrainingSession ----------

    [Test]
    public async Task StartSession_PlanNotFound_ShouldReturnNotFoundAndNotCommit()
    {
        SetupPlan(null);
        var handler = new StartTrainingSessionCommand.Handler(_planRepositoryMock.Object, _userServiceMock.Object, _unitOfWorkMock.Object);

        var result = await handler.Handle(new StartTrainingSessionCommand(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.StatusCode).IsEqualTo(404);
        _unitOfWorkMock.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task StartSession_PreviousSessionNotInPlan_ShouldReturnNotFound()
    {
        SetupPlan(TrainingPlanFactory.CreatePlanWithSession(out _, _userId));
        var handler = new StartTrainingSessionCommand.Handler(_planRepositoryMock.Object, _userServiceMock.Object, _unitOfWorkMock.Object);

        var result = await handler.Handle(new StartTrainingSessionCommand(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.Message).IsEqualTo("Training session not found.");
    }

    [Test]
    public async Task StartSession_FromTemplate_ShouldAddStartedSessionAndCommit()
    {
        var plan = TrainingPlanFactory.CreatePlanWithSession(out var template, _userId);
        SetupPlan(plan);
        var handler = new StartTrainingSessionCommand.Handler(_planRepositoryMock.Object, _userServiceMock.Object, _unitOfWorkMock.Object);

        var result = await handler.Handle(new StartTrainingSessionCommand(plan.Id.Value, template.Id), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
        var newSession = plan.Sessions.Single(x => x.Id == result.Value);
        await Assert.That(newSession.IsStarted).IsTrue();
        await Assert.That(plan.Sessions.Count).IsEqualTo(2);
        _unitOfWorkMock.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---------- EndTrainingSession ----------

    private EndTrainingSessionCommand.Handler CreateEndHandler()
        => new(_userServiceMock.Object, _planRepositoryMock.Object, _comparisonServiceMock.Object, _unitOfWorkMock.Object);

    [Test]
    public async Task EndSession_NotStarted_ShouldReturnBadRequestAndNotCommit()
    {
        var plan = TrainingPlanFactory.CreatePlanWithSession(out var template, _userId);
        SetupPlan(plan);

        var result = await CreateEndHandler().Handle(new EndTrainingSessionCommand(plan.Id.Value, template.Id), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.StatusCode).IsEqualTo(400);
        await Assert.That(template.IsCompleted).IsFalse();
        _unitOfWorkMock.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task EndSession_AlreadyCompleted_ShouldReturnNotFound()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started, _userId);
        plan.SessionSetAsEnded(started);
        SetupPlan(plan);

        var result = await CreateEndHandler().Handle(new EndTrainingSessionCommand(plan.Id.Value, started.Id), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.StatusCode).IsEqualTo(404);
    }

    [Test]
    public async Task EndSession_Started_ShouldEndCommitAndReturnComparison()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started, _userId);
        SetupPlan(plan);
        var comparison = new SessionComparisonDto { SessionId = started.Id };
        _comparisonServiceMock
            .Setup(x => x.CompareSessionsAsync(started.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(comparison);

        var result = await CreateEndHandler().Handle(new EndTrainingSessionCommand(plan.Id.Value, started.Id), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value).IsSameReferenceAs(comparison);
        await Assert.That(started.IsCompleted).IsTrue();
        _unitOfWorkMock.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---------- AddExercise ----------

    private AddExerciseCommand.Handler CreateAddExerciseHandler()
        => new(_planRepositoryMock.Object, _exerciseRepositoryMock.Object, _userServiceMock.Object, _unitOfWorkMock.Object);

    [Test]
    public async Task AddExercise_ExerciseNotFound_ShouldReturnBadRequest()
    {
        var plan = TrainingPlanFactory.CreatePlanWithSession(out var session, _userId);
        SetupPlan(plan);
        _exerciseRepositoryMock
            .Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Exercise?)null);

        var result = await CreateAddExerciseHandler()
            .Handle(new AddExerciseCommand(plan.Id.Value, session.Id, Guid.NewGuid()), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.Message).IsEqualTo("Exercise not found.");
        await Assert.That(session.Exercises).IsEmpty();
    }

    [Test]
    public async Task AddExercise_Valid_ShouldAppendWithNextOrderIndex()
    {
        var plan = TrainingPlanFactory.CreatePlanWithSession(out var session, _userId);
        SetupPlan(plan);
        var exercise = Exercise.Create("Squat", "Back squat", ExerciseType.Strength, MuscleGroup.Legs);
        _exerciseRepositoryMock
            .Setup(x => x.GetByIdAsync(exercise.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(exercise);

        var handler = CreateAddExerciseHandler();
        await handler.Handle(new AddExerciseCommand(plan.Id.Value, session.Id, exercise.Id), CancellationToken.None);
        var result = await handler.Handle(new AddExerciseCommand(plan.Id.Value, session.Id, exercise.Id), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(session.Exercises.Count).IsEqualTo(2);
        await Assert.That(session.Exercises[1].Id).IsEqualTo(result.Value);
        await Assert.That(session.Exercises[1].OrderIndex).IsEqualTo(2);
        await Assert.That(session.Exercises[1].StrengthDetails).IsNotNull();
    }
}

using MealMind.Modules.Training.Domain.Events;
using MealMind.Modules.Training.Domain.TrainingPlan;
using MealMind.Shared.Abstractions.Exception;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;

namespace MealMind.Modules.Training.Tests.Unit.Domain;

public class TrainingPlanTest
{
    [Test]
    public async Task Create_ShouldBeActiveAndRaiseEventWithOwnId()
    {
        var userId = UserId.New();

        var plan = TrainingPlan.Create("Push day", DayOfWeek.Friday, userId);

        await Assert.That(plan.IsActive).IsTrue();
        await Assert.That(plan.PlannedOn).IsEqualTo(DayOfWeek.Friday);
        await Assert.That(plan.UserId).IsEqualTo(userId);
        await Assert.That(plan.Sessions).IsEmpty();

        var domainEvent = plan.DomainEvents.OfType<TrainingPlanChangedDomainEvent>().Single();
        await Assert.That(domainEvent.TrainingPlanId).IsEqualTo(plan.Id.Value);
        await Assert.That(domainEvent.UserId).IsEqualTo(userId.Value);
    }

    [Test]
    public async Task AddSession_SameSessionTwice_ShouldThrow()
    {
        var plan = TrainingPlanFactory.CreatePlanWithSession(out var session);

        await Assert.That(() => plan.AddSession(session))
            .Throws<DomainException>()
            .WithMessage("Cannot add identical training session to the training plan.");
    }

    [Test]
    public async Task StartNewSession_FromTemplate_ShouldReturnStartedCloneWithCopiedExercises()
    {
        var plan = TrainingPlanFactory.CreatePlanWithSession(out var template);
        var exerciseId = Guid.NewGuid();
        plan.AddSessionExercise(template, SessionExercise.CreateEmpty(exerciseId, 1, ExerciseType.Strength));

        var started = plan.StartNewSession(template);

        await Assert.That(started.Id).IsNotEqualTo(template.Id);
        await Assert.That(started.IsStarted).IsTrue();
        await Assert.That(started.IsCompleted).IsFalse();
        await Assert.That(started.Name).IsEqualTo(template.Name);
        await Assert.That(started.Exercises.Count).IsEqualTo(1);
        await Assert.That(started.Exercises[0].ExerciseId).IsEqualTo(exerciseId);
        await Assert.That(started.Exercises[0].Id).IsNotEqualTo(template.Exercises[0].Id);
    }

    [Test]
    public async Task StartNewSession_SessionFromAnotherPlan_ShouldThrow()
    {
        var plan = TrainingPlanFactory.CreatePlan();
        TrainingPlanFactory.CreatePlanWithSession(out var foreignSession);

        await Assert.That(() => plan.StartNewSession(foreignSession))
            .Throws<DomainException>()
            .WithMessage("Cannot clone training session that does not belong to the training plan.");
    }

    [Test]
    public async Task StartNewSession_FromSessionInProgress_ShouldThrow()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started);

        await Assert.That(() => plan.StartNewSession(started))
            .Throws<DomainException>()
            .WithMessage("Cannot clone a training session that is currently in progress.");
    }

    [Test]
    public async Task StartNewSession_FromCompletedSession_ShouldSucceed()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started);
        plan.SessionSetAsEnded(started);

        var next = plan.StartNewSession(started);

        await Assert.That(next.IsStarted).IsTrue();
        await Assert.That(next.IsCompleted).IsFalse();
    }

    [Test]
    public async Task SessionSetAsEnded_StartedSession_ShouldSetEndedAt()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started);

        plan.SessionSetAsEnded(started);

        await Assert.That(started.IsCompleted).IsTrue();
        await Assert.That(started.EndedAt).IsNotNull();
        await Assert.That(started.EndedAt >= started.StartedAt).IsTrue();
    }

    [Test]
    public async Task SessionSetAsEnded_NotStartedSession_ShouldThrow()
    {
        var plan = TrainingPlanFactory.CreatePlanWithSession(out var template);

        await Assert.That(() => plan.SessionSetAsEnded(template))
            .Throws<DomainException>()
            .WithMessage("Cannot end a training session that has not started.");
    }

    [Test]
    public async Task SessionSetAsEnded_AlreadyEnded_ShouldThrow()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started);
        plan.SessionSetAsEnded(started);

        await Assert.That(() => plan.SessionSetAsEnded(started))
            .Throws<DomainException>()
            .WithMessage("Training session is already ended.");
    }

    [Test]
    public async Task SessionSetAsEnded_SessionFromAnotherPlan_ShouldThrow()
    {
        var plan = TrainingPlanFactory.CreatePlan();
        TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var foreignStarted);

        await Assert.That(() => plan.SessionSetAsEnded(foreignStarted))
            .Throws<DomainException>()
            .WithMessage("Cannot set as ended training session that does not belong to the training plan.");
    }

    [Test]
    public async Task AddSessionExercise_CompletedSession_ShouldThrow()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started);
        plan.SessionSetAsEnded(started);

        await Assert.That(() =>
                plan.AddSessionExercise(started, SessionExercise.CreateEmpty(Guid.NewGuid(), 1, ExerciseType.Strength)))
            .Throws<DomainException>()
            .WithMessage("Training session is already completed.");
    }

    [Test]
    public async Task AddSessionExercise_SessionFromAnotherPlan_ShouldThrow()
    {
        var plan = TrainingPlanFactory.CreatePlan();
        TrainingPlanFactory.CreatePlanWithSession(out var foreignSession);

        await Assert.That(() =>
                plan.AddSessionExercise(foreignSession, SessionExercise.CreateEmpty(Guid.NewGuid(), 1, ExerciseType.Strength)))
            .Throws<DomainException>()
            .WithMessage("Training session does not belong to the training plan.");
    }

    [Test]
    public async Task UpdateStrengthDetails_ValidSets_ShouldReplaceDetails()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started);
        var exercise = SessionExercise.CreateEmpty(Guid.NewGuid(), 1, ExerciseType.Strength);
        plan.AddSessionExercise(started, exercise);

        plan.UpdateSessionExerciseStrengthDetails(started.Id, exercise.Id, new StrengthDetails([
            new ExerciseSet(1, 10, 50m, SetType.Warmup),
            new ExerciseSet(2, 8, 70m, SetType.Working)
        ]));

        await Assert.That(exercise.StrengthDetails!.Sets.Count).IsEqualTo(2);
        await Assert.That(exercise.StrengthDetails.Sets[1].Weight).IsEqualTo(70m);
    }

    [Test]
    public async Task UpdateStrengthDetails_EmptySets_ShouldThrow()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started);
        var exercise = SessionExercise.CreateEmpty(Guid.NewGuid(), 1, ExerciseType.Strength);
        plan.AddSessionExercise(started, exercise);

        await Assert.That(() => plan.UpdateSessionExerciseStrengthDetails(started.Id, exercise.Id, new StrengthDetails()))
            .Throws<DomainException>()
            .WithMessage("Strength details must contain at least one set.");
    }

    [Test]
    public async Task UpdateStrengthDetails_OnCardioExercise_ShouldThrow()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started);
        var exercise = SessionExercise.CreateEmpty(Guid.NewGuid(), 1, ExerciseType.Cardio);
        plan.AddSessionExercise(started, exercise);

        await Assert.That(() => plan.UpdateSessionExerciseStrengthDetails(started.Id, exercise.Id,
                new StrengthDetails([new ExerciseSet(1, 8, 60m, SetType.Working)])))
            .Throws<DomainException>()
            .WithMessage("Cannot set strength details on a cardio exercise.");
    }

    [Test]
    public async Task UpdateStrengthDetails_CompletedSession_ShouldThrow()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started);
        var exercise = SessionExercise.CreateEmpty(Guid.NewGuid(), 1, ExerciseType.Strength);
        plan.AddSessionExercise(started, exercise);
        plan.SessionSetAsEnded(started);

        await Assert.That(() => plan.UpdateSessionExerciseStrengthDetails(started.Id, exercise.Id,
                new StrengthDetails([new ExerciseSet(1, 8, 60m, SetType.Working)])))
            .Throws<DomainException>()
            .WithMessage("Cannot modify a completed training session.");
    }

    [Test]
    public async Task UpdateStrengthDetails_UnknownExercise_ShouldThrow()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started);

        await Assert.That(() => plan.UpdateSessionExerciseStrengthDetails(started.Id, Guid.NewGuid(),
                new StrengthDetails([new ExerciseSet(1, 8, 60m, SetType.Working)])))
            .Throws<DomainException>()
            .WithMessage("Exercise does not belong to the training session.");
    }

    [Test]
    public async Task UpdateCardioDetails_OnStrengthExercise_ShouldThrow()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started);
        var exercise = SessionExercise.CreateEmpty(Guid.NewGuid(), 1, ExerciseType.Strength);
        plan.AddSessionExercise(started, exercise);

        await Assert.That(() => plan.UpdateSessionCardioDetails(started.Id, exercise.Id, CardioDetails.CreateEmpty()))
            .Throws<DomainException>()
            .WithMessage("Cannot set cardio details on a strength exercise.");
    }

    [Test]
    public async Task UpdateCardioDetails_CompletedSession_ShouldThrow()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started);
        var exercise = SessionExercise.CreateEmpty(Guid.NewGuid(), 1, ExerciseType.Cardio);
        plan.AddSessionExercise(started, exercise);
        plan.SessionSetAsEnded(started);

        await Assert.That(() => plan.UpdateSessionCardioDetails(started.Id, exercise.Id, CardioDetails.CreateEmpty()))
            .Throws<DomainException>()
            .WithMessage("Cannot modify a completed training session.");
    }

    [Test]
    public async Task UpdateCardioDetails_ValidCardio_ShouldReplaceDetails()
    {
        var plan = TrainingPlanFactory.CreatePlanWithStartedSession(out _, out var started);
        var exercise = SessionExercise.CreateEmpty(Guid.NewGuid(), 1, ExerciseType.Cardio);
        plan.AddSessionExercise(started, exercise);

        var cardio = CardioDetails.CreateEmpty() with { DurationInMinutes = 30, DistanceInKm = 5.2m };
        plan.UpdateSessionCardioDetails(started.Id, exercise.Id, cardio);

        await Assert.That(exercise.CardioDetails!.DurationInMinutes).IsEqualTo(30);
        await Assert.That(exercise.CardioDetails.DistanceInKm).IsEqualTo(5.2m);
    }
}

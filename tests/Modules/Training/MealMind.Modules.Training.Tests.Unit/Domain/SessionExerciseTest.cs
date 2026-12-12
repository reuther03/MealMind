using MealMind.Modules.Training.Domain.TrainingPlan;

namespace MealMind.Modules.Training.Tests.Unit.Domain;

public class SessionExerciseTest
{
    [Test]
    public async Task CreateEmpty_StrengthExercise_ShouldHaveEmptyStrengthDetailsAndNoCardio()
    {
        var exercise = SessionExercise.CreateEmpty(Guid.NewGuid(), 1, ExerciseType.Strength);

        await Assert.That(exercise.StrengthDetails).IsNotNull();
        await Assert.That(exercise.StrengthDetails!.Sets).IsEmpty();
        await Assert.That(exercise.CardioDetails).IsNull();
    }

    [Test]
    [Arguments(ExerciseType.Cardio)]
    [Arguments(ExerciseType.Other)]
    public async Task CreateEmpty_NonStrengthExercise_ShouldHaveEmptyCardioDetailsAndNoStrength(ExerciseType type)
    {
        var exercise = SessionExercise.CreateEmpty(Guid.NewGuid(), 1, type);

        await Assert.That(exercise.CardioDetails).IsNotNull();
        await Assert.That(exercise.StrengthDetails).IsNull();
    }

    [Test]
    public async Task CloneForNewSession_ShouldCopyValuesButCreateNewEntity()
    {
        var exerciseId = Guid.NewGuid();
        var plan = TrainingPlanFactory.CreatePlanWithSession(out var session);
        var original = SessionExercise.CreateEmpty(exerciseId, 3, ExerciseType.Strength, "keep elbows in");
        plan.AddSessionExercise(session, original);
        plan.UpdateSessionExerciseStrengthDetails(session.Id, original.Id,
            new StrengthDetails([new ExerciseSet(1, 8, 60m, SetType.Working)]));

        var clone = original.CloneForNewSession();

        await Assert.That(clone.Id).IsNotEqualTo(original.Id);
        await Assert.That(clone.ExerciseId).IsEqualTo(exerciseId);
        await Assert.That(clone.OrderIndex).IsEqualTo(3);
        await Assert.That(clone.Notes).IsEqualTo("keep elbows in");
        await Assert.That(clone.StrengthDetails!.Sets.Count).IsEqualTo(1);
        await Assert.That(clone.StrengthDetails.Sets[0]).IsEqualTo(original.StrengthDetails!.Sets[0]);
        // Sets must be copies (EF owned types cannot be shared between two owners).
        await Assert.That(ReferenceEquals(clone.StrengthDetails.Sets[0], original.StrengthDetails.Sets[0])).IsFalse();
    }
}

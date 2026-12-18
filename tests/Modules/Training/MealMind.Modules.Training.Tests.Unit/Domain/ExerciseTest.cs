using MealMind.Modules.Training.Domain.TrainingPlan;

namespace MealMind.Modules.Training.Tests.Unit.Domain;

public class ExerciseTest
{
    [Test]
    public async Task Create_StrengthWithoutMuscleGroup_ShouldThrow()
    {
        await Assert.That(() => Exercise.Create("Bench press", "Flat bench", ExerciseType.Strength, null))
            .Throws<ArgumentException>();
    }

    [Test]
    public async Task Create_CardioWithoutMuscleGroup_ShouldSucceed()
    {
        var exercise = Exercise.Create("Running", "Outdoor run", ExerciseType.Cardio, null);

        await Assert.That(exercise.MuscleGroup).IsNull();
        await Assert.That(exercise.IsCustom).IsFalse();
    }
}

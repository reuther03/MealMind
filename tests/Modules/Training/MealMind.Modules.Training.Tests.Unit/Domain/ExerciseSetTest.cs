using MealMind.Modules.Training.Domain.TrainingPlan;
using MealMind.Shared.Abstractions.Exception;

namespace MealMind.Modules.Training.Tests.Unit.Domain;

public class ExerciseSetTest
{
    [Test]
    public async Task Create_ValidData_ShouldSetAllProperties()
    {
        var set = new ExerciseSet(1, 8, 60m, SetType.Working, 90);

        await Assert.That(set.SetNumber).IsEqualTo(1);
        await Assert.That(set.Repetitions).IsEqualTo(8);
        await Assert.That(set.Weight).IsEqualTo(60m);
        await Assert.That(set.SetType).IsEqualTo(SetType.Working);
        await Assert.That(set.RestTimeInSeconds).IsEqualTo(90);
    }

    [Test]
    public async Task Create_ZeroWeight_ShouldBeAllowedForBodyweightExercises()
    {
        var set = new ExerciseSet(1, 12, 0m, SetType.Working);

        await Assert.That(set.Weight).IsEqualTo(0m);
        await Assert.That(set.RestTimeInSeconds).IsNull();
    }

    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    public async Task Create_NonPositiveRepetitions_ShouldThrow(int repetitions)
    {
        await Assert.That(() => new ExerciseSet(1, repetitions, 60m, SetType.Working))
            .Throws<DomainException>()
            .WithMessage("Repetitions must be a positive integer.");
    }

    [Test]
    public async Task Create_NegativeWeight_ShouldThrow()
    {
        await Assert.That(() => new ExerciseSet(1, 8, -1m, SetType.Working))
            .Throws<DomainException>()
            .WithMessage("Weight must be a positive integer.");
    }

    [Test]
    [Arguments(0)]
    [Arguments(-30)]
    public async Task Create_NonPositiveRestTime_ShouldThrow(int restTime)
    {
        await Assert.That(() => new ExerciseSet(1, 8, 60m, SetType.Working, restTime))
            .Throws<DomainException>()
            .WithMessage("Rest time must be a positive integer.");
    }

    [Test]
    public async Task Equality_SameValues_ShouldBeEqual()
    {
        var first = new ExerciseSet(1, 8, 60m, SetType.Working, 90);
        var second = new ExerciseSet(1, 8, 60m, SetType.Working, 90);

        await Assert.That(first).IsEqualTo(second);
    }
}

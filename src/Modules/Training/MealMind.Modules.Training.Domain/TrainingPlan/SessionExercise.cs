using MealMind.Shared.Abstractions.Exception;
using MealMind.Shared.Abstractions.Kernel.Primitives;

namespace MealMind.Modules.Training.Domain.TrainingPlan;

public class SessionExercise : Entity<Guid>
{
    public Guid ExerciseId { get; private set; }
    public Exercise Exercise { get; private set; } = null!;
    public int OrderIndex { get; private set; }
    public string? Notes { get; private set; }
    public StrengthDetails? StrengthDetails { get; private set; }
    public CardioDetails? CardioDetails { get; private set; }

    private SessionExercise()
    {
    }

    private SessionExercise(Guid exerciseId, int orderIndex, StrengthDetails? strengthDetails,
        CardioDetails? cardioDetails, string? notes) :
        base(Guid.NewGuid())
    {
        if (strengthDetails == null && cardioDetails == null)
            throw new ArgumentException("Either strength details or cardio details must be provided.");

        if (strengthDetails != null && cardioDetails != null)
            throw new ArgumentException(
                "Cannot provide both strength and cardio details — an exercise is either strength or cardio.");

        ExerciseId = exerciseId;
        OrderIndex = orderIndex;
        Notes = notes;
        StrengthDetails = strengthDetails;
        CardioDetails = cardioDetails;
    }

    public static SessionExercise CreateEmpty(Guid exerciseId, int orderIndex, ExerciseType type,
        string? notes = null)
    {
        var strength = type == ExerciseType.Strength ? new StrengthDetails() : null;
        var cardio = type == ExerciseType.Strength ? null : CardioDetails.CreateEmpty();
        return new SessionExercise(exerciseId, orderIndex, strength, cardio, notes);
    }

    public SessionExercise CloneForNewSession()
    {
        // Sets are copied (with { }), not shared: EF owned instances can't belong to two owners.
        var strength = StrengthDetails is not null
            ? new StrengthDetails(StrengthDetails.Sets.Select(s => s with { }).ToList())
            : null;
        var cardio = CardioDetails is not null
            ? CardioDetails with { }
            : null;

        return new SessionExercise(ExerciseId, OrderIndex, strength, cardio, Notes);
    }


    internal void UpdateStrengthDetails(StrengthDetails strengthDetails)
    {
        if (strengthDetails == null)
            throw new DomainException("Strength details cannot be null.");

        if (CardioDetails is not null)
            throw new DomainException("Cannot set strength details on a cardio exercise.");

        if (strengthDetails.Sets.Count == 0)
            throw new DomainException("Strength details must contain at least one set.");

        StrengthDetails = strengthDetails;
    }

    internal void UpdateCardioDetails(CardioDetails cardioDetails)
    {
        if (StrengthDetails is not null)
            throw new DomainException("Cannot set cardio details on a strength exercise.");

        CardioDetails = cardioDetails ?? throw new ArgumentNullException(nameof(cardioDetails));
    }
}

using MealMind.Modules.Training.Application.Abstractions.Database;
using MealMind.Shared.Abstractions.Exception;
using MealMind.Shared.Contracts.Dto.Training;
using Microsoft.EntityFrameworkCore;

namespace MealMind.Modules.Training.Infrastructure.Database.Services;

internal class SessionComparisonService : ISessionComparisonService
{
    private readonly TrainingDbContext _dbContext;

    public SessionComparisonService(TrainingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<SessionComparisonDto> CompareSessionsAsync(Guid currentSessionId, CancellationToken cancellationToken)
    {
        var plan = await _dbContext.TrainingPlans
            .Include(x => x.Sessions)
            .ThenInclude(s => s.Exercises)
            .ThenInclude(e => e.Exercise)
            .FirstOrDefaultAsync(x => x.Sessions.Any(s => s.Id == currentSessionId), cancellationToken);

        if (plan is null)
            throw new DomainException("Training plan not found for the current session.");

        var currentSession = plan.Sessions.FirstOrDefault(s => s.Id == currentSessionId);
        if (currentSession is null)
            throw new DomainException("Current session not found.");

        var previousSession = plan.Sessions
            .Where(s => s.IsCompleted && s.Id != currentSessionId && s.Name == currentSession.Name)
            .OrderByDescending(s => s.EndedAt)
            .FirstOrDefault();

        var sessionsToComparisonDto = new SessionComparisonDto
        {
            SessionId = currentSession.Id,
            PreviousSessionId = previousSession?.Id,
            EndedAt = currentSession.EndedAt!.Value,
            PreviousEndedAt = previousSession?.EndedAt,
            Current = new SessionStatsDto
            {
                ExercisesCount = currentSession.Exercises.Count,
                TotalSets = currentSession.Exercises.Sum(x => x.StrengthDetails?.Sets.Count ?? 0),
                TotalVolume = currentSession.Exercises.Sum(x => x.StrengthDetails?.Sets.Sum(s => s.Weight * s.Repetitions) ?? 0),
                CardioDurationInMinutes = currentSession.Exercises.Sum(x => x.CardioDetails?.DurationInMinutes ?? 0),
                CardioCaloriesBurned = currentSession.Exercises.Sum(x => x.CardioDetails?.CaloriesBurned ?? 0)
            },
            Previous = previousSession is not null
                ? new SessionStatsDto
                {
                    ExercisesCount = previousSession.Exercises.Count,
                    TotalSets = previousSession.Exercises.Sum(x => x.StrengthDetails?.Sets.Count ?? 0),
                    TotalVolume = previousSession.Exercises.Sum(x => x.StrengthDetails?.Sets.Sum(s => s.Weight * s.Repetitions) ?? 0),
                    CardioDurationInMinutes = previousSession.Exercises.Sum(x => x.CardioDetails?.DurationInMinutes ?? 0),
                    CardioCaloriesBurned = previousSession.Exercises.Sum(x => x.CardioDetails?.CaloriesBurned ?? 0)
                }
                : null,
            Exercises = currentSession.Exercises.Select(currentExercise =>
            {
                var previousExercise = previousSession?.Exercises.FirstOrDefault(e => e.ExerciseId == currentExercise.ExerciseId);
                return new ExerciseComparisonDto
                {
                    ExerciseName = currentExercise.Exercise.Name,
                    ExerciseType = currentExercise.Exercise.Type.ToString(),
                    CurrentBestWeight = currentExercise.StrengthDetails?.Sets.Count > 0 ? currentExercise.StrengthDetails.Sets.Max(s => s.Weight) : null,
                    CurrentBestReps = currentExercise.StrengthDetails?.Sets.Count > 0 ? currentExercise.StrengthDetails.Sets.Max(s => s.Repetitions) : null,
                    PreviousBestWeight = previousExercise?.StrengthDetails?.Sets.Count > 0 ? previousExercise.StrengthDetails!.Sets.Max(s => s.Weight) : null,
                    PreviousBestReps = previousExercise?.StrengthDetails?.Sets.Count > 0 ? previousExercise.StrengthDetails!.Sets.Max(s => s.Repetitions) : null,
                    WeightDelta = previousExercise is not null &&
                                  currentExercise.StrengthDetails is not null &&
                                  previousExercise.StrengthDetails!.Sets.Count > 0 &&
                                  currentExercise.StrengthDetails.Sets.Count > 0
                        ? currentExercise.StrengthDetails.Sets.Max(s => s.Weight) - previousExercise.StrengthDetails!.Sets.Max(s => s.Weight)
                        : null,
                    RepsDelta = previousExercise is not null &&
                                currentExercise.StrengthDetails is not null &&
                                previousExercise.StrengthDetails!.Sets.Count > 0 &&
                                currentExercise.StrengthDetails.Sets.Count > 0
                        ? currentExercise.StrengthDetails.Sets.Max(s => s.Repetitions) - previousExercise.StrengthDetails!.Sets.Max(s => s.Repetitions)
                        : null,
                    CurrentVolume = currentExercise.StrengthDetails?.Sets.Sum(s => s.Weight * s.Repetitions),
                    PreviousVolume = previousExercise?.StrengthDetails?.Sets.Sum(s => s.Weight * s.Repetitions),
                    VolumeDelta = previousExercise is not null && currentExercise.StrengthDetails is not null
                        ? currentExercise.StrengthDetails.Sets.Sum(s => s.Weight * s.Repetitions) -
                        previousExercise.StrengthDetails!.Sets.Sum(s => s.Weight * s.Repetitions)
                        : null,
                    CurrentDurationInMinutes = currentExercise.CardioDetails?.DurationInMinutes,
                    PreviousDurationInMinutes = previousExercise?.CardioDetails?.DurationInMinutes,
                    DurationDelta = previousExercise is not null && currentExercise.CardioDetails is not null
                        ? currentExercise.CardioDetails.DurationInMinutes - previousExercise.CardioDetails!.DurationInMinutes
                        : null,
                    CurrentDistanceInKm = currentExercise.CardioDetails?.DistanceInKm,
                    PreviousDistanceInKm = previousExercise?.CardioDetails?.DistanceInKm,
                    DistanceDelta = previousExercise is not null && currentExercise.CardioDetails is not null
                        ? currentExercise.CardioDetails.DistanceInKm - previousExercise.CardioDetails!.DistanceInKm
                        : null,
                    CurrentCaloriesBurned = currentExercise.CardioDetails?.CaloriesBurned,
                    PreviousCaloriesBurned = previousExercise?.CardioDetails?.CaloriesBurned,
                    CaloriesBurnedDelta = previousExercise is not null && currentExercise.CardioDetails is not null
                        ? currentExercise.CardioDetails.CaloriesBurned - previousExercise.CardioDetails!.CaloriesBurned
                        : null
                };
            }).ToList()
        };

        return sessionsToComparisonDto;
    }
}

using MealMind.Modules.Nutrition.Application.Abstractions;
using MealMind.Modules.Nutrition.Application.Abstractions.Database;
using MealMind.Shared.Abstractions.QueriesAndCommands.Commands;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.Nutrition;
using MealMind.Shared.Contracts.Result;

namespace MealMind.Modules.Nutrition.Application.Features.Commands.UpdateNutritionTargetCommand;

public record UpdateNutritionTargetCommand(
    Guid NutritionTargetId,
    decimal Calories,
    NutritionInGramsPayload? NutritionInGramsPayload,
    NutritionInPercentPayload? NutritionInPercentPayload,
    decimal WaterIntake,
    List<DayOfWeek>? ActiveDays
) : ICommand<bool>
{
    public sealed class Handler : ICommandHandler<UpdateNutritionTargetCommand, bool>
    {
        private readonly IUserProfileRepository _userProfileRepository;
        private readonly IDailyLogRepository _dailyLogRepository;
        private readonly IUserService _userService;
        private readonly IUnitOfWork _unitOfWork;

        public Handler(IUserProfileRepository userProfileRepository, IDailyLogRepository dailyLogRepository, IUserService userService,
            IUnitOfWork unitOfWork)
        {
            _userProfileRepository = userProfileRepository;
            _dailyLogRepository = dailyLogRepository;
            _userService = userService;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<bool>> Handle(UpdateNutritionTargetCommand command,
            CancellationToken cancellationToken)
        {
            var nutritionTarget = await _userProfileRepository.GetNutritionTargetByIdAsync(command.NutritionTargetId, _userService.UserId!, cancellationToken);
            if (nutritionTarget is null)
                return Result<bool>.NotFound("User profile not found.");

            if (command.NutritionInGramsPayload is null && command.NutritionInPercentPayload is null)
                return Result<bool>.BadRequest("Either Nutrition in grams or Nutrition in percent must be provided.");

            if (command.NutritionInGramsPayload is not null && command.NutritionInPercentPayload is not null)
                return Result<bool>.BadRequest(
                    "Only one of Nutrition in grams or Nutrition in percent can be provided.");

            if (command.NutritionInGramsPayload is not null)
            {
                nutritionTarget.UpdateForGrams(
                    command.Calories,
                    command.NutritionInGramsPayload.ProteinInGrams,
                    command.NutritionInGramsPayload.CarbohydratesInGrams,
                    command.NutritionInGramsPayload.FatsInGrams,
                    command.WaterIntake);
            }
            else
            {
                nutritionTarget.UpdateForPercentages(
                    command.Calories,
                    command.NutritionInPercentPayload!.ProteinInPercent,
                    command.NutritionInPercentPayload.CarbohydratesInPercent,
                    command.NutritionInPercentPayload.FatsInPercent,
                    command.WaterIntake);
            }

            var newDays = command.ActiveDays ?? Enum.GetValues<DayOfWeek>().ToList();
            var otherDays = nutritionTarget.ActiveDays.Select(d => d.DayOfWeek).ToList();


            nutritionTarget.UpdateActiveDays(newDays);

            // Daily logs are pre-created with the goal at that time - days from today on get the new goal.
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var upcomingLogs = await _dailyLogRepository.GetFromDateAsync(today, _userService.UserId!, cancellationToken);
            foreach (var dailyLog in upcomingLogs.Where(x => newDays.Contains(x.CurrentDate.DayOfWeek)))
                dailyLog.UpdateCaloriesGoal(nutritionTarget.Calories);

            await _unitOfWork.CommitAsync(cancellationToken);

            return Result<bool>.Ok(true);
        }
    }
}

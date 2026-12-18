using MealMind.Modules.Nutrition.Application.Abstractions;
using MealMind.Modules.Nutrition.Application.Abstractions.Database;
using MealMind.Modules.Nutrition.Domain.Tracking;
using MealMind.Shared.Abstractions.QueriesAndCommands.Commands;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Result;

namespace MealMind.Modules.Nutrition.Application.Features.Commands.CreateDailyLogCommand;

/// <summary>
/// Creates a daily log for a day outside the pre-created window (e.g. days before sign-up),
/// so the user can log food or weight retroactively.
/// </summary>
public record CreateDailyLogCommand(DateOnly Date) : ICommand<Guid>
{
    public sealed class Handler : ICommandHandler<CreateDailyLogCommand, Guid>
    {
        private readonly IDailyLogRepository _dailyLogRepository;
        private readonly IUserProfileRepository _userProfileRepository;
        private readonly IUserService _userService;
        private readonly IUnitOfWork _unitOfWork;

        public Handler(IDailyLogRepository dailyLogRepository, IUserProfileRepository userProfileRepository, IUserService userService,
            IUnitOfWork unitOfWork)
        {
            _dailyLogRepository = dailyLogRepository;
            _userProfileRepository = userProfileRepository;
            _userService = userService;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<Guid>> Handle(CreateDailyLogCommand command, CancellationToken cancellationToken)
        {
            var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);

            // +1 day: the client sends its local date, which can be ahead of UTC.
            if (command.Date > todayUtc.AddDays(1))
                return Result<Guid>.BadRequest("Cannot create a daily log for a future date.");

            if (command.Date < todayUtc.AddYears(-5))
                return Result<Guid>.BadRequest("Daily logs can be created for at most 5 years back.");

            var user = await _userProfileRepository.GetWithIncludesByIdAsync(_userService.UserId!, cancellationToken);
            if (user is null)
                return Result<Guid>.BadRequest("User profile not found.");

            if (await _dailyLogRepository.ExistsWithDateAsync(command.Date, user.Id, cancellationToken))
                return Result<Guid>.BadRequest("Daily log for this date already exists.");

            var caloriesGoal = user.GetCaloriesGoalFor(command.Date.DayOfWeek);
            if (caloriesGoal is null)
                return Result<Guid>.BadRequest($"No nutrition target covers {command.Date.DayOfWeek}.");

            var dailyLog = DailyLog.CreateWithMeals(command.Date, caloriesGoal.Value, user.Id);

            await _dailyLogRepository.AddAsync(dailyLog, cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);

            return Result<Guid>.Ok(dailyLog.Id.Value);
        }
    }
}

using MealMind.Modules.Nutrition.Application.Abstractions;
using MealMind.Modules.Nutrition.Application.Abstractions.Database;
using MealMind.Modules.Nutrition.Domain.Food;
using MealMind.Shared.Abstractions.QueriesAndCommands.Commands;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Result;

namespace MealMind.Modules.Nutrition.Application.Features.Commands.UpdateFoodEntryCommand;

/// <summary>Changes the quantity of a food entry; a different MealType moves it to that meal of the same day.</summary>
public record UpdateFoodEntryCommand(DateOnly DailyLogDate, Guid FoodEntryId, decimal QuantityInGrams, MealType MealType)
    : ICommand<bool>
{
    public sealed class Handler : ICommandHandler<UpdateFoodEntryCommand, bool>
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

        public async Task<Result<bool>> Handle(UpdateFoodEntryCommand command, CancellationToken cancellationToken)
        {
            if (command.QuantityInGrams <= 0)
                return Result<bool>.BadRequest("Quantity must be greater than zero.");

            if (_userService.UserId is null)
                return Result<bool>.Unauthorized("User is not authenticated.");

            var user = await _userProfileRepository.GetByIdAsync(_userService.UserId, cancellationToken);
            if (user is null)
                return Result<bool>.BadRequest("User profile not found.");

            var dailyLog = await _dailyLogRepository.GetByDateAsync(command.DailyLogDate, user.Id, cancellationToken);
            if (dailyLog is null)
                return Result<bool>.NotFound("Daily log not found for the specified date.");

            dailyLog.UpdateFoodEntry(command.FoodEntryId, command.QuantityInGrams, command.MealType);

            await _unitOfWork.CommitAsync(cancellationToken);

            return Result<bool>.Ok(true);
        }
    }
}

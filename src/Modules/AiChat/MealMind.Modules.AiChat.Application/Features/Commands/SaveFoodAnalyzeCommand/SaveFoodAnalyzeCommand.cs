using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Abstractions.QueriesAndCommands.Commands;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Result;
using MealMind.Shared.Events.AiChat;

namespace MealMind.Modules.AiChat.Application.Features.Commands.SaveFoodAnalyzeCommand;

// SessionId is a plain Guid: the ImageAnalyzeSessionId value object has no JSON converter, so it could not be bound from the body.
public record SaveFoodAnalyzeCommand(
    Guid SessionId,
    Guid? CorrectionId,
    EstimationMode EstimationMode,
    DateOnly LogDate,
    int MealType
) : ICommand<bool>
{
    public sealed class Handler : ICommandHandler<SaveFoodAnalyzeCommand, bool>
    {
        private readonly IAiChatUserRepository _userRepository;
        private readonly IImageAnalyzeRepository _imageAnalyzeRepository;
        private readonly IUserService _userService;
        private readonly IOutboxService _outboxService;
        private readonly IUnitOfWork _unitOfWork;

        public Handler(IAiChatUserRepository userRepository, IImageAnalyzeRepository imageAnalyzeRepository, IUserService userService,
            IOutboxService outboxService, IUnitOfWork unitOfWork)
        {
            _userRepository = userRepository;
            _imageAnalyzeRepository = imageAnalyzeRepository;
            _userService = userService;
            _outboxService = outboxService;
            _unitOfWork = unitOfWork;
        }


        public async Task<Result<bool>> Handle(SaveFoodAnalyzeCommand command, CancellationToken cancellationToken)
        {
            if (!Enum.IsDefined(command.EstimationMode))
                return Result<bool>.BadRequest("Invalid estimation mode.");

            // Nutrition MealType: Breakfast = 0 ... Other = 4.
            if (command.MealType is < 0 or > 4)
                return Result<bool>.BadRequest("Invalid meal type.");

            // Nutrition creates a missing daily log for this date, so keep the same range as POST /dailylog.
            var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);
            if (command.LogDate > todayUtc.AddDays(1) || command.LogDate < todayUtc.AddYears(-5))
                return Result<bool>.BadRequest("Log date must be between 5 years ago and today.");

            if (_userService.UserId is null)
                return Result<bool>.Unauthorized("User is not authenticated.");

            var user = await _userRepository.GetByUserIdAsync(_userService.UserId, cancellationToken);
            if (user is null)
                return Result<bool>.NotFound("AI Chat user not found.");

            var session = await _imageAnalyzeRepository.GetByIdAsync(command.SessionId, user.Id, cancellationToken);
            if (session is null)
                return Result<bool>.NotFound("Image analyze session not found.");

            var imageAnalyze = command.CorrectionId == null
                ? session.ImageAnalyze
                : session.Corrections.FirstOrDefault(c => c.Id == command.CorrectionId);

            if (imageAnalyze is null)
                return Result<bool>.NotFound("Image analyze correction not found.");

            var caloriesEstimation = CalculateEstimation(
                command.EstimationMode,
                imageAnalyze.CaloriesMin,
                imageAnalyze.CaloriesMax);

            var proteinsEstimation = CalculateEstimation(
                command.EstimationMode,
                imageAnalyze.ProteinMin,
                imageAnalyze.ProteinMax);

            var carbohydratesEstimation = CalculateEstimation(
                command.EstimationMode,
                imageAnalyze.CarbsMin,
                imageAnalyze.CarbsMax);

            var fatsEstimation = CalculateEstimation(
                command.EstimationMode,
                imageAnalyze.FatMin,
                imageAnalyze.FatMax);

            // Marked first, so saving the same result again is rejected. The commit result is checked:
            // without it a failed save would still send the event and the result could be logged twice.
            imageAnalyze.MarkAsSaved();
            var commit = await _unitOfWork.CommitAsync(cancellationToken);
            if (!commit.IsSuccess)
                return Result<bool>.InternalServerError("Failed to save the analysis. Please try again.");

            await _outboxService.SaveAsync(
                new ImageAnalyzeCreatedEvent(
                    user.Id,
                    imageAnalyze.FoodName,
                    imageAnalyze.TotalQuantityInGrams,
                    caloriesEstimation, proteinsEstimation,
                    carbohydratesEstimation, fatsEstimation,
                    command.LogDate,
                    command.MealType
                ),
                cancellationToken);

            return Result.Ok(true);
        }
    }

    private static decimal CalculateEstimation(EstimationMode nutritionEstimationMode, decimal min, decimal max)
    {
        return nutritionEstimationMode switch
        {
            EstimationMode.Minimal => min,
            EstimationMode.Average => (min + max) / 2,
            EstimationMode.Maximal => max,
            _ => throw new ApplicationException("Invalid estimation mode.")
        };
    }
}
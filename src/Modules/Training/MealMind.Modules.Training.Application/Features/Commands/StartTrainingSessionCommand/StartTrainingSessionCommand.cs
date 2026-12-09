using MealMind.Modules.Training.Application.Abstractions.Database;
using MealMind.Modules.Training.Domain.TrainingPlan;
using MealMind.Shared.Abstractions.QueriesAndCommands.Commands;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Result;

namespace MealMind.Modules.Training.Application.Features.Commands.StartTrainingSessionCommand;

public record StartTrainingSessionCommand(Guid TrainingPlanId, Guid PreviousTrainingSessionId) : ICommand<Guid>
{
    public sealed class Handler : ICommandHandler<StartTrainingSessionCommand, Guid>
    {
        private readonly ITrainingPlanRepository _trainingPlanRepository;
        private readonly IUserService _userService;
        private readonly IUnitOfWork _unitOfWork;

        public Handler(ITrainingPlanRepository trainingPlanRepository, IUserService userService, IUnitOfWork unitOfWork)
        {
            _trainingPlanRepository = trainingPlanRepository;
            _userService = userService;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<Guid>> Handle(StartTrainingSessionCommand command, CancellationToken cancellationToken)
        {
            var userId = _userService.UserId;

            var trainingPlan = await _trainingPlanRepository.GetByIdAsync(command.TrainingPlanId, userId!, cancellationToken);
            if (trainingPlan is null)
                return Result<Guid>.NotFound("Training plan not found.");

            var previousTrainingSession = trainingPlan.Sessions.FirstOrDefault(x => x.Id == command.PreviousTrainingSessionId);
            if (previousTrainingSession is null)
                return Result<Guid>.NotFound("Training session not found.");

            var newTrainingSession = trainingPlan.StartNewSession(previousTrainingSession);

            trainingPlan.AddSession(newTrainingSession);

            await _unitOfWork.CommitAsync(cancellationToken);
            return Result<Guid>.Ok(newTrainingSession.Id);
        }
    }
}

using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Application.Features.Payloads;
using MealMind.Modules.AiChat.Domain.ImageAnalyze;
using MealMind.Shared.Abstractions.QueriesAndCommands.Commands;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Result;
using Microsoft.AspNetCore.Http;

namespace MealMind.Modules.AiChat.Application.Features.Commands.GetCaloriesFromImageCommand;

public record GetCaloriesFromImageCommand(
    Guid? SessionId,
    string? Prompt,
    IFormFile Image
)
    : ICommand<AnalyzedImageStructuredResponse>
{
    public sealed class Handler : ICommandHandler<GetCaloriesFromImageCommand, AnalyzedImageStructuredResponse>
    {
        private readonly IAiChatUserRepository _userRepository;
        private readonly IImageAnalyzeRepository _imageAnalyzeRepository;
        private readonly IAiChatService _aiChatService;
        private readonly IUserService _userService;
        private readonly IUnitOfWork _unitOfWork;


        public Handler(IAiChatUserRepository userRepository, IImageAnalyzeRepository imageAnalyzeRepository, IAiChatService aiChatService,
            IUserService userService, IUnitOfWork unitOfWork)
        {
            _userRepository = userRepository;
            _imageAnalyzeRepository = imageAnalyzeRepository;
            _aiChatService = aiChatService;
            _userService = userService;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<AnalyzedImageStructuredResponse>> Handle(GetCaloriesFromImageCommand command, CancellationToken cancellationToken)
        {
            var user = await _userRepository.GetByUserIdAsync(_userService.UserId!, cancellationToken);
            if (user is null)
                return Result<AnalyzedImageStructuredResponse>.NotFound("AI Chat user not found.");

            var response = await _aiChatService.AnalyzeImageWithPromptAsync(
                command.Prompt,
                command.Image,
                cancellationToken
            );

            // SessionId is the FK of the Corrections relation: null for the first analysis (the session points to it),
            // set by EF for corrections added via AddCorrection. Guid.Empty violated the FK and nothing was saved.
            var foodImageAnalyze = ImageAnalyze.Create(
                null, response.FoodName, command.Prompt, null, response.ImageBytes,
                response.TotalMinEstimatedCalories, response.TotalMaxEstimatedCalories,
                response.TotalMinEstimatedProteins, response.TotalMaxEstimatedProteins,
                response.TotalMinEstimatedCarbohydrates, response.TotalMaxEstimatedCarbohydrates,
                response.TotalMinEstimatedFats, response.TotalMaxEstimatedFats,
                response.TotalConfidenceScore, response.TotalQuantityInGrams
            );

            // The client needs these ids to send a correction or to save the result to the daily log.
            Guid sessionId;
            Guid? correctionId = null;

            if (command.SessionId != null)
            {
                var existingSession = await _imageAnalyzeRepository.GetByIdAsync(command.SessionId.Value, user.Id, cancellationToken);
                if (existingSession is null)
                    return Result<AnalyzedImageStructuredResponse>.NotFound("Image analyze session not found.");

                existingSession.AddCorrection(foodImageAnalyze);
                sessionId = existingSession.Id.Value;
                correctionId = foodImageAnalyze.Id;
            }
            else
            {
                var session = ImageAnalyzeSession.Create(user.Id, foodImageAnalyze);
                await _imageAnalyzeRepository.AddAsync(session, cancellationToken);
                sessionId = session.Id.Value;
            }

            // Without this check the client would get ids of rows that were never stored, and the save would fail with 404.
            var commit = await _unitOfWork.CommitAsync(cancellationToken);
            if (!commit.IsSuccess)
                return Result<AnalyzedImageStructuredResponse>.InternalServerError("Failed to store the analysis. Please try again.");

            return Result.Ok(response with { SessionId = sessionId, CorrectionId = correctionId });
        }
    }
}
using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Abstractions.Services;
using MealMind.Modules.AiChat.Application.Features.Payloads;
using MealMind.Modules.AiChat.Domain.AiUsage;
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
        private readonly IAiUsageLimiter _aiUsageLimiter;
        private readonly IUserService _userService;
        private readonly IUnitOfWork _unitOfWork;


        public Handler(IAiChatUserRepository userRepository, IImageAnalyzeRepository imageAnalyzeRepository,
            IAiChatService aiChatService,
            IUserService userService, IUnitOfWork unitOfWork, IAiUsageLimiter aiUsageLimiter)
        {
            _userRepository = userRepository;
            _imageAnalyzeRepository = imageAnalyzeRepository;
            _aiChatService = aiChatService;
            _aiUsageLimiter = aiUsageLimiter;
            _userService = userService;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<AnalyzedImageStructuredResponse>> Handle(GetCaloriesFromImageCommand command,
            CancellationToken cancellationToken)
        {
            var user = await _userRepository.GetByUserIdAsync(_userService.UserId!, cancellationToken);
            if (user is null)
                return Result<AnalyzedImageStructuredResponse>.NotFound("AI Chat user not found.");

            if (command.Prompt is { } prompt)
            {
                if (prompt.Length > 2000)
                    return Result<AnalyzedImageStructuredResponse>.BadRequest("Prompt must be 2000 characters or fewer.");

                if (AiTokenCounter.Count(prompt) > user.PromptTokensLimit)
                    return Result<AnalyzedImageStructuredResponse>.BadRequest(AiTokenCounter.PromptLimitMessage);
            }

            var imageError = await ImageUpload.GetValidationErrorAsync(command.Image, cancellationToken);
            if (imageError is not null)
                return Result<AnalyzedImageStructuredResponse>.BadRequest(imageError);

            ImageAnalyzeSession? existingSession = null;
            Guid sessionId;
            Guid? correctionId = null;

            if (command.SessionId != null)
            {
                existingSession =
                    await _imageAnalyzeRepository.GetByIdAsync(command.SessionId.Value, user.Id, cancellationToken);
                if (existingSession is null)
                    return Result<AnalyzedImageStructuredResponse>.NotFound("Image analyze session not found.");

                if (existingSession.Corrections.Count >= user.ImageAnalysisCorrectionPromptLimit)
                    return Result<AnalyzedImageStructuredResponse>.BadRequest("You have reached the maximum number of corrections for this session.");
            }

            var aiResult = await _aiUsageLimiter.ExecuteAsync(user.Id, user.Tier, AiUsageKind.ImageAnalysis,
                () => _aiChatService.AnalyzeImageWithPromptAsync(
                    command.Prompt,
                    command.Image,
                    cancellationToken
                ), cancellationToken);

            if (!aiResult.IsSuccess)
                return aiResult;

            var response = aiResult.Value!;

            var foodImageAnalyze = ImageAnalyze.Create(
                null, response.FoodName, command.Prompt, null, response.ImageBytes,
                response.TotalMinEstimatedCalories, response.TotalMaxEstimatedCalories,
                response.TotalMinEstimatedProteins, response.TotalMaxEstimatedProteins,
                response.TotalMinEstimatedCarbohydrates, response.TotalMaxEstimatedCarbohydrates,
                response.TotalMinEstimatedFats, response.TotalMaxEstimatedFats,
                response.TotalConfidenceScore, response.TotalQuantityInGrams
            );

            if (existingSession is not null)
            {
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

            var commit = await _unitOfWork.CommitAsync(cancellationToken);
            if (!commit.IsSuccess)
                return Result<AnalyzedImageStructuredResponse>.InternalServerError(
                    "Failed to store the analysis. Please try again.");

            return Result.Ok(response with { SessionId = sessionId, CorrectionId = correctionId });
        }
    }
}

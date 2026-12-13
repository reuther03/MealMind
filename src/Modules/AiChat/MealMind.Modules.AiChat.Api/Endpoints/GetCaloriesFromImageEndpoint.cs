using MealMind.Modules.AiChat.Application.Features;
using MealMind.Modules.AiChat.Application.Features.Commands.GetCaloriesFromImageCommand;
using MealMind.Shared.Abstractions.Api;
using MealMind.Shared.Abstractions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace MealMind.Modules.AiChat.Api.Endpoints;

public class GetCaloriesFromImageEndpoint : EndpointBase
{
    public override void AddEndpoint(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapPost("/get-calories-from-image",
                async (
                    [FromForm] Guid? sessionId,
                    [FromForm] string? prompt,
                    IFormFile image,
                    ISender sender) =>
                {
                    var result = await sender.Send(new GetCaloriesFromImageCommand(sessionId, prompt, image));
                    return result;
                })
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Ai)
            .WithMetadata(new RequestSizeLimitAttribute(ImageUpload.MaxRequestBytes))
            .DisableAntiforgery()
            .WithDocumentation("Get Calories From Image",
                "Analyzes food image using AI vision model and returns detailed nutrition estimates. Pass the returned sessionId with a new prompt to send a correction; save the result with save-food-analyze. Requires multipart/form-data.",
                """
                Form Data:
                - sessionId: "8b1f6a3e-2c4f-4a90-9c7e-6b1f2e3d4a5b" (optional - set to correct an earlier analysis)
                - prompt: "Analyze this burger meal" (optional)
                - image: <multipart_file> (required - JPEG/PNG image)
                """,
                """
                {
                  "value": {
                    "sessionId": "8b1f6a3e-2c4f-4a90-9c7e-6b1f2e3d4a5b",
                    "correctionId": null,
                    "detectedFoods": [
                      {
                        "foodName": "Cheeseburger",
                        "minEstimatedCalories": 450,
                        "maxEstimatedCalories": 650,
                        "minEstimatedProteins": 20,
                        "maxEstimatedProteins": 30,
                        "minEstimatedCarbohydrates": 35,
                        "maxEstimatedCarbohydrates": 45,
                        "minEstimatedFats": 18,
                        "maxEstimatedFats": 28,
                        "quantityInGrams": 250,
                        "confidenceScore": 0.92
                      }
                    ],
                    "totalMinEstimatedCalories": 450,
                    "totalMaxEstimatedCalories": 650,
                    "totalMinEstimatedProteins": 20,
                    "totalMaxEstimatedProteins": 30,
                    "totalMinEstimatedCarbohydrates": 35,
                    "totalMaxEstimatedCarbohydrates": 45,
                    "totalMinEstimatedFats": 18,
                    "totalMaxEstimatedFats": 28,
                    "totalConfidenceScore": 0.92,
                    "totalQuantityInGrams": 250,
                    "foodName": "Cheeseburger",
                    "userDescription": "Analyze this burger meal"
                  },
                  "isSuccess": true,
                  "statusCode": 200,
                  "message": null
                }
                """
            );
    }
}

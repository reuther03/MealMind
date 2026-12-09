using MealMind.Modules.Nutrition.Application.Features.Queries.GetUserProfileQuery;
using MealMind.Shared.Abstractions.Api;
using MealMind.Shared.Abstractions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace MealMind.Modules.Nutrition.Api.Endpoints.Get;

public class GetUserProfileEndpoint : EndpointBase
{
    public override void AddEndpoint(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapGet("/user-profile",
                async (ISender sender) =>
                {
                    var result = await sender.Send(new GetUserProfileQuery());
                    return result;
                })
            .RequireAuthorization()
            .WithDocumentation("Get User Profile",
                "Returns the nutrition profile: personal data and nutrition targets (with ids used by PUT /nutrition-target).",
                "GET /user-profile",
                """
                {
                  "value": {
                    "username": "Testuser",
                    "personalData": { "gender": "Male", "dateOfBirth": "1995-01-01", "weight": 80, "height": 180, "weightTarget": 75, "activityLevel": "Moderate" },
                    "nutritionTargets": [
                      { "id": "b6c7...", "calories": 2500, "proteinGrams": 160, "carbohydratesGrams": 300, "fatsGrams": 72, "waterIntake": 3, "activeDays": [1, 2, 3, 4, 5, 6, 0] }
                    ]
                  },
                  "isSuccess": true,
                  "statusCode": 200,
                  "message": null
                }
                """);
    }
}

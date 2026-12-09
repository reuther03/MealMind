using MealMind.Modules.Nutrition.Application.Features.Queries.GetFavoriteFoodsQuery;
using MealMind.Shared.Abstractions.Api;
using MealMind.Shared.Abstractions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace MealMind.Modules.Nutrition.Api.Endpoints.Get;

public class GetFavoriteFoodsEndpoint : EndpointBase
{
    public override void AddEndpoint(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapGet("/favorite-foods",
                async (ISender sender) =>
                {
                    var result = await sender.Send(new GetFavoriteFoodsQuery());
                    return result;
                })
            .RequireAuthorization()
            .WithDocumentation("Get Favorite Foods",
                "Returns the current user's favorite foods, sorted by name.",
                "GET /favorite-foods",
                """
                {
                  "value": [ { "id": "8a44cb47-48c6-441e-9184-9bde1e6a5a1c", "name": "Oats", "nutritionPer100G": { "calories": 379 } } ],
                  "isSuccess": true,
                  "statusCode": 200,
                  "message": null
                }
                """);
    }
}

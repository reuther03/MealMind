using MealMind.Modules.Nutrition.Application.Features.Commands.RemoveFavoriteFoodCommand;
using MealMind.Shared.Abstractions.Api;
using MealMind.Shared.Abstractions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace MealMind.Modules.Nutrition.Api.Endpoints.Delete;

public class RemoveFavoriteFoodEndpoint : EndpointBase
{
    public override void AddEndpoint(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapDelete("/favorite-foods/{foodId:guid}",
                async (Guid foodId, ISender sender) =>
                {
                    var result = await sender.Send(new RemoveFavoriteFoodCommand(foodId));
                    return result;
                })
            .RequireAuthorization()
            .WithDocumentation("Remove Favorite Food",
                "Removes a food from the current user's favorites.",
                "DELETE /favorite-foods/8a44cb47-48c6-441e-9184-9bde1e6a5a1c",
                """
                {
                  "value": true,
                  "isSuccess": true,
                  "statusCode": 200,
                  "message": null
                }
                """);
    }
}

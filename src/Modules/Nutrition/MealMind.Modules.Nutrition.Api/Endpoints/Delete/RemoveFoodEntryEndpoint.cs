using MealMind.Modules.Nutrition.Application.Features.Commands.RemoveFoodEntryCommand;
using MealMind.Shared.Abstractions.Api;
using MealMind.Shared.Abstractions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace MealMind.Modules.Nutrition.Api.Endpoints.Delete;

public class RemoveFoodEntryEndpoint : EndpointBase
{
    public override void AddEndpoint(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapDelete("/dailylog/food/{foodEntryId:guid}",
                async (Guid foodEntryId, DateOnly date, ISender sender) =>
                {
                    var result = await sender.Send(new RemoveFoodEntryCommand(date, foodEntryId));
                    return result;
                })
            .RequireAuthorization()
            .WithDocumentation("Remove Food Entry",
                "Removes a food entry from the user's daily log for the given date.",
                """
                DELETE /dailylog/food/8b3c7d92-4f6e-4a1c-9e2b-5f8a3c6d1e9f?date=2026-11-25
                """,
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

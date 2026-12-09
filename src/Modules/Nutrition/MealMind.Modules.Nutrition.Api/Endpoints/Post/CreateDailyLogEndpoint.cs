using MealMind.Modules.Nutrition.Application.Features.Commands.CreateDailyLogCommand;
using MealMind.Shared.Abstractions.Api;
using MealMind.Shared.Abstractions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace MealMind.Modules.Nutrition.Api.Endpoints.Post;

public class CreateDailyLogEndpoint : EndpointBase
{
    public override void AddEndpoint(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapPost("/dailylog",
                async (CreateDailyLogCommand request, ISender sender) =>
                {
                    var result = await sender.Send(request);
                    return result;
                })
            .RequireAuthorization()
            .WithDocumentation("Create Daily Log",
                "Creates an empty daily log (one meal per meal type) for a day that doesn't have one yet, e.g. a day before sign-up. The calories goal comes from the nutrition target active on that day of the week.",
                """
                POST /dailylog
                {
                  "date": "2026-11-20"
                }
                """,
                """
                {
                  "value": "3f2a1c9e-8b7d-4e6f-a5c4-1d2e3f4a5b6c",
                  "isSuccess": true,
                  "statusCode": 200,
                  "message": null
                }
                """);
    }
}

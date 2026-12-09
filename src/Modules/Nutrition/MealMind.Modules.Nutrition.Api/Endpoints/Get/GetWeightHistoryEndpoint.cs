using MealMind.Modules.Nutrition.Application.Features.Queries.GetWeightHistoryQuery;
using MealMind.Shared.Abstractions.Api;
using MealMind.Shared.Abstractions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace MealMind.Modules.Nutrition.Api.Endpoints.Get;

public class GetWeightHistoryEndpoint : EndpointBase
{
    public override void AddEndpoint(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapGet("/daily-log/weights",
                async (DateOnly from, DateOnly to, ISender sender) =>
                {
                    var result = await sender.Send(new GetWeightHistoryQuery(from, to));
                    return result;
                })
            .RequireAuthorization()
            .WithDocumentation("Get Weight History",
                "Returns the weights logged in daily logs between two dates (inclusive). Days without a weight are skipped.",
                """
                GET /daily-log/weights?from=2026-10-28&to=2026-11-26
                """,
                """
                {
                  "value": [
                    { "date": "2026-11-24", "weight": 82.4 },
                    { "date": "2026-11-25", "weight": 82.1 }
                  ],
                  "isSuccess": true,
                  "statusCode": 200,
                  "message": null
                }
                """);
    }
}

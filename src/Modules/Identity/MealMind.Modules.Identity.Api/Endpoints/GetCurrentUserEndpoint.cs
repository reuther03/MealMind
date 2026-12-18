using MealMind.Modules.Identity.Application.Features.Queries;
using MealMind.Shared.Abstractions.Api;
using MealMind.Shared.Abstractions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace MealMind.Modules.Identity.Api.Endpoints;

internal sealed class GetCurrentUserEndpoint : EndpointBase
{
    public override void AddEndpoint(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapGet("/identity/me",
                async (ISender sender) =>
                {
                    var result = await sender.Send(new GetCurrentUserQuery());
                    return result;
                })
            .RequireAuthorization()
            .WithDocumentation("Get Current User",
                "Returns the authenticated user's identity details (id, email, username) and subscription: tier, Stripe status, end of the current period and whether a billing account exists.",
                "",
                """
                {
                  "value": {
                    "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
                    "email": "john.doe@example.com",
                    "username": "johndoe",
                    "subscriptionTier": "Standard",
                    "subscriptionStatus": "active",
                    "currentPeriodEnd": "2026-12-26T10:00:00Z",
                    "hasBillingAccount": true
                  },
                  "isSuccess": true,
                  "statusCode": 200,
                  "message": null
                }
                """
            );
    }
}

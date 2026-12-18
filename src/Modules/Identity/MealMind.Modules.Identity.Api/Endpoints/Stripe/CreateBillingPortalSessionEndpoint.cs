using MealMind.Modules.Identity.Application.Features.Commands.Stripe.CreateBillingPortalSessionCommand;
using MealMind.Shared.Abstractions.Api;
using MealMind.Shared.Abstractions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace MealMind.Modules.Identity.Api.Endpoints.Stripe;

public class CreateBillingPortalSessionEndpoint : EndpointBase
{
    public override void AddEndpoint(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapPost("/billing-portal",
                async (ISender sender) =>
                {
                    var result = await sender.Send(new CreateBillingPortalSessionCommand());
                    return result;
                })
            .RequireAuthorization()
            .WithDocumentation("Create Billing Portal Session",
                "Returns a URL to the Stripe Customer Portal, where the user cancels the subscription, updates the card or downloads invoices. Changes come back through the Stripe webhook. Requires an earlier checkout (Stripe customer).",
                "{}",
                """
                {
                  "value": "https://billing.stripe.com/p/session/test_a1b2c3",
                  "isSuccess": true,
                  "statusCode": 200,
                  "message": null
                }
                """
            );
    }
}

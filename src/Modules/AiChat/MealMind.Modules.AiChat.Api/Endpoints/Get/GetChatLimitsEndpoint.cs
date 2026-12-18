using MealMind.Modules.AiChat.Application.Features.Queries.GetChatLimitsQuery;
using MealMind.Shared.Abstractions.Api;
using MealMind.Shared.Abstractions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace MealMind.Modules.AiChat.Api.Endpoints.Get;

public class GetChatLimitsEndpoint : EndpointBase
{
    public override void AddEndpoint(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapGet("/chat-limits",
                async (ISender sender) =>
                {
                    var result = await sender.Send(new GetChatLimitsQuery());
                    return result;
                })
            .RequireAuthorization()
            .WithDocumentation(
                "Get Chat Limits",
                "Returns how many conversations the authenticated user has, the limit of the plan and whether a new conversation can be started.",
                "",
                """
                {
                  "value": {
                    "activeConversations": 2,
                    "conversationsLimit": 2,
                    "canStartConversation": false
                  },
                  "isSuccess": true,
                  "statusCode": 200,
                  "message": null
                }
                """
            );
    }
}

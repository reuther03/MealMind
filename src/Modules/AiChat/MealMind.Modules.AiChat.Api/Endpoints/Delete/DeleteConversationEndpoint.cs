using MealMind.Modules.AiChat.Application.Features.Commands.DeleteConversationCommand;
using MealMind.Shared.Abstractions.Api;
using MealMind.Shared.Abstractions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace MealMind.Modules.AiChat.Api.Endpoints.Delete;

public class DeleteConversationEndpoint : EndpointBase
{
    public override void AddEndpoint(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapDelete("/conversation/{conversationId:guid}",
                async (Guid conversationId, ISender sender) =>
                {
                    var result = await sender.Send(new DeleteConversationCommand(conversationId));
                    return result;
                })
            .RequireAuthorization()
            .WithDocumentation("Delete Conversation",
                "Permanently deletes one of the current user's conversations with all its messages. Does not give back daily AI messages.",
                "DELETE /conversation/8a44cb47-48c6-441e-9184-9bde1e6a5a1c",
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

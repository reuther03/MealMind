using MealMind.Modules.Nutrition.Application.Features.Commands.UpdateFoodEntryCommand;
using MealMind.Modules.Nutrition.Domain.Food;
using MealMind.Shared.Abstractions.Api;
using MealMind.Shared.Abstractions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace MealMind.Modules.Nutrition.Api.Endpoints.Update;

public class UpdateFoodEntryEndpoint : EndpointBase
{
    public override void AddEndpoint(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapPatch("/dailylog/food/{foodEntryId:guid}",
                async (Guid foodEntryId, UpdateFoodEntryRequest request, ISender sender) =>
                {
                    var result = await sender.Send(new UpdateFoodEntryCommand(
                        request.DailyLogDate, foodEntryId, request.QuantityInGrams, request.MealType));
                    return result;
                })
            .RequireAuthorization()
            .WithDocumentation("Update Food Entry",
                "Changes the quantity of a food entry. A different mealType moves the entry to that meal of the same day. MealType: 0=Breakfast, 1=Lunch, 2=Dinner, 3=Snack, 4=Other.",
                """
                PATCH /dailylog/food/8b3c7d92-4f6e-4a1c-9e2b-5f8a3c6d1e9f
                {
                  "dailyLogDate": "2026-11-25",
                  "quantityInGrams": 150,
                  "mealType": 1
                }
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

public record UpdateFoodEntryRequest(DateOnly DailyLogDate, decimal QuantityInGrams, MealType MealType);

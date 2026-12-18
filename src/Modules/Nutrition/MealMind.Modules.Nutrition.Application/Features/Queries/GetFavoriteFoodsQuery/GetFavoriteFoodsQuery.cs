using MealMind.Modules.Nutrition.Application.Abstractions.Database;
using MealMind.Shared.Abstractions.QueriesAndCommands.Queries;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.Nutrition;
using MealMind.Shared.Contracts.Result;
using Microsoft.EntityFrameworkCore;

namespace MealMind.Modules.Nutrition.Application.Features.Queries.GetFavoriteFoodsQuery;

public record GetFavoriteFoodsQuery : IQuery<List<FoodDto>>
{
    public sealed class Handler : IQueryHandler<GetFavoriteFoodsQuery, List<FoodDto>>
    {
        private readonly INutritionDbContext _dbContext;
        private readonly IUserService _userService;

        public Handler(INutritionDbContext dbContext, IUserService userService)
        {
            _dbContext = dbContext;
            _userService = userService;
        }

        public async Task<Result<List<FoodDto>>> Handle(GetFavoriteFoodsQuery query, CancellationToken cancellationToken = default)
        {
            var user = await _dbContext.UserProfiles.FindAsync([_userService.UserId], cancellationToken);
            if (user is null)
                return Result<List<FoodDto>>.BadRequest("User not found.");

            var favoriteIds = user.FavoriteFoods.ToList();
            if (favoriteIds.Count == 0)
                return Result<List<FoodDto>>.Ok([]);

            var foods = await _dbContext.Foods
                .Where(x => favoriteIds.Contains(x.Id))
                .OrderBy(x => x.Name)
                .ToListAsync(cancellationToken);

            var foodsDto = foods
                .Select(x => new FoodDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    Barcode = x.Barcode,
                    Brand = x.Brand,
                    ImageUrl = x.ImageUrl,
                    IsPrivate = x.IsPrivate,
                    NutritionPer100G = new NutrimentsPer100GDto
                    {
                        Calories = x.NutritionPer100G.Calories,
                        Protein = x.NutritionPer100G.Protein,
                        Carbohydrates = x.NutritionPer100G.Carbohydrates,
                        Fat = x.NutritionPer100G.Fat,
                        Fiber = x.NutritionPer100G.Fiber,
                        Sugar = x.NutritionPer100G.Sugar,
                        SaturatedFat = x.NutritionPer100G.SaturatedFat,
                        Sodium = x.NutritionPer100G.Sodium,
                        Salt = x.NutritionPer100G.Salt,
                        Cholesterol = x.NutritionPer100G.Cholesterol
                    },
                    CreatedAt = x.CreatedAt,
                    FoodSource = x.FoodDataSource
                })
                .ToList();

            return Result<List<FoodDto>>.Ok(foodsDto);
        }
    }
}

using MealMind.Modules.Nutrition.Application.Abstractions.Database;
using MealMind.Shared.Abstractions.QueriesAndCommands.Queries;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.Nutrition;
using MealMind.Shared.Contracts.Result;
using Microsoft.EntityFrameworkCore;

namespace MealMind.Modules.Nutrition.Application.Features.Queries.GetWeightHistoryQuery;

/// <summary>Daily weights in a date range - only days with a weight logged, without meals (lightweight for charts).</summary>
public record GetWeightHistoryQuery(DateOnly From, DateOnly To) : IQuery<List<WeightEntryDto>>
{
    public sealed class Handler : IQueryHandler<GetWeightHistoryQuery, List<WeightEntryDto>>
    {
        private readonly INutritionDbContext _dbContext;
        private readonly IUserService _userService;

        public Handler(INutritionDbContext dbContext, IUserService userService)
        {
            _dbContext = dbContext;
            _userService = userService;
        }

        public async Task<Result<List<WeightEntryDto>>> Handle(GetWeightHistoryQuery query, CancellationToken cancellationToken = default)
        {
            if (query.From > query.To)
                return Result<List<WeightEntryDto>>.BadRequest("Start date cannot be after end date.");

            var userId = _userService.UserId;

            // Older logs store 0 for "not weighed" - treated as missing, like null.
            var weights = await _dbContext.DailyLogs
                .Where(x => x.UserId == userId && x.CurrentDate >= query.From && x.CurrentDate <= query.To &&
                            x.CurrentWeight != null && x.CurrentWeight > 0)
                .OrderBy(x => x.CurrentDate)
                .Select(x => new WeightEntryDto
                {
                    Date = x.CurrentDate,
                    Weight = x.CurrentWeight!.Value
                })
                .ToListAsync(cancellationToken);

            return Result<List<WeightEntryDto>>.Ok(weights);
        }
    }
}

using MealMind.Modules.Nutrition.Application.Abstractions.Database;
using MealMind.Modules.Nutrition.Domain.Tracking;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Infrastructure.Postgres;
using Microsoft.EntityFrameworkCore;

namespace MealMind.Modules.Nutrition.Infrastructure.Database.Repositories;

internal class DailyLogRepository : Repository<DailyLog, NutritionDbContext>, IDailyLogRepository
{
    private readonly NutritionDbContext _context;

    public DailyLogRepository(NutritionDbContext dbContext) : base(dbContext)
    {
        _context = dbContext;
    }

    public async Task<DailyLog?> GetByDateAsync(DateOnly date, UserId userId, CancellationToken cancellationToken = default)
        => await _context.DailyLogs
            .Include(x => x.Meals)
            .ThenInclude(x => x.Foods)
            .FirstOrDefaultAsync(x => x.CurrentDate == date && x.UserId == userId, cancellationToken);

    public async Task<Meal?> GetMealByIdAsync(Guid mealId, CancellationToken cancellationToken = default)
        => await _context.DailyLogs
            .Include(x => x.Meals)
            .ThenInclude(x => x.Foods)
            .Where(x => x.Meals
                .Any(m => m.Id.Value == mealId))
            .SelectMany(x => x.Meals)
            .FirstOrDefaultAsync(m => m.Id.Value == mealId, cancellationToken);

    public async Task<bool> ExistsWithDateAsync(DateOnly date, UserId userId, CancellationToken cancellationToken = default)
        => await _context.DailyLogs
            .AnyAsync(x => x.CurrentDate == date && x.UserId == userId, cancellationToken);

    // Without meals: callers only touch day-level fields (e.g. CaloriesGoal).
    public async Task<List<DailyLog>> GetFromDateAsync(DateOnly fromDate, UserId userId, CancellationToken cancellationToken = default)
        => await _context.DailyLogs
            .Where(x => x.UserId == userId && x.CurrentDate >= fromDate)
            .ToListAsync(cancellationToken);
}
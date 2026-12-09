using MealMind.Modules.Nutrition.Application.Abstractions.Database;
using MealMind.Shared.Abstractions.QueriesAndCommands.Queries;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.Nutrition;
using MealMind.Shared.Contracts.Result;

namespace MealMind.Modules.Nutrition.Application.Features.Queries.GetUserProfileQuery;

/// <summary>Nutrition profile: personal data and nutrition targets (with ids needed to edit them).</summary>
public record GetUserProfileQuery : IQuery<UserProfileDto>
{
    public sealed class Handler : IQueryHandler<GetUserProfileQuery, UserProfileDto>
    {
        private readonly IUserProfileRepository _userProfileRepository;
        private readonly IUserService _userService;

        public Handler(IUserProfileRepository userProfileRepository, IUserService userService)
        {
            _userProfileRepository = userProfileRepository;
            _userService = userService;
        }

        public async Task<Result<UserProfileDto>> Handle(GetUserProfileQuery query, CancellationToken cancellationToken = default)
        {
            var user = await _userProfileRepository.GetWithIncludesByIdAsync(_userService.UserId!, cancellationToken);
            if (user is null)
                return Result<UserProfileDto>.BadRequest("User profile not found.");

            var personalData = user.PersonalData;

            return Result<UserProfileDto>.Ok(new UserProfileDto
            {
                Username = user.Username.Value,
                PersonalData = personalData is null
                    ? null
                    : new PersonalDataDto
                    {
                        Gender = personalData.Gender.ToString(),
                        DateOfBirth = personalData.DateOfBirth,
                        Weight = personalData.Weight,
                        Height = personalData.Height,
                        WeightTarget = personalData.WeightTarget,
                        ActivityLevel = personalData.ActivityLevel.ToString()
                    },
                NutritionTargets = user.NutritionTargets
                    .Select(t => new NutritionTargetDto
                    {
                        Id = t.Id,
                        Calories = t.Calories,
                        ProteinGrams = t.ProteinGrams,
                        CarbohydratesGrams = t.CarbohydratesGrams,
                        FatsGrams = t.FatsGrams,
                        WaterIntake = t.WaterIntake,
                        ActiveDays = t.ActiveDays.Select(d => d.DayOfWeek).OrderBy(d => ((int)d + 6) % 7).ToList()
                    })
                    .OrderBy(t => t.ActiveDays.Count == 0 ? 7 : ((int)t.ActiveDays[0] + 6) % 7)
                    .ToList()
            });
        }
    }
}

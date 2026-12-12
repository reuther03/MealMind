using MealMind.Shared.Abstractions.Kernel.ValueObjects;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Abstractions.Services;

namespace MealMind.Shared.Tests;

public sealed class TestUserService : IUserService
{
    public bool IsAuthenticated => UserId is not null && Email is not null && UserName is not null;
    public UserId? UserId { get; private set; }
    public Email? Email { get; private set; }
    public Name? UserName { get; private set; }

    public void SetUser(UserId userId, string email = "test@mealmind.local", string username = "TestUser")
    {
        UserId = userId;
        Email = new Email(email);
        UserName = new Name(username);
    }

    public void Clear()
    {
        UserId = null;
        Email = null;
        UserName = null;
    }
}

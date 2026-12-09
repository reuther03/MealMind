using MealMind.Modules.Identity.Application.Abstractions.Database;
using MealMind.Modules.Identity.Application.Abstractions.Services;
using MealMind.Modules.Identity.Application.Features.Commands.Stripe.CreateCheckoutSessionCommand;
using MealMind.Modules.Identity.Domain.IdentityUser;
using MealMind.Shared.Abstractions.Kernel.ValueObjects;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Abstractions.Services;
using Moq;

namespace MealMind.Modules.Identity.Tests.Unit.Stripe.Commands;

public class CreateCheckoutSessionCommandTest
{
    private readonly Mock<IStripeService> _stripeServiceMock;
    private readonly Mock<IUserService> _userServiceMock;
    private readonly Mock<IIdentityUserRepository> _identityUserRepositoryMock;

    public CreateCheckoutSessionCommandTest()
    {
        _stripeServiceMock = new Mock<IStripeService>();
        _userServiceMock = new Mock<IUserService>();
        _identityUserRepositoryMock = new Mock<IIdentityUserRepository>();

        _userServiceMock.Setup(x => x.UserId).Returns(UserId.New());
    }

    private CreateCheckoutSessionCommand.Handler CreateHandler()
        => new(_stripeServiceMock.Object, _userServiceMock.Object, _identityUserRepositoryMock.Object);

    private static void VerifyNoCheckout(Mock<IStripeService> stripe)
        => stripe.Verify(x => x.CreateCheckoutSessionAsync(It.IsAny<Guid>(), It.IsAny<SubscriptionTier>(), It.IsAny<string>()),
            Times.Never);

    [Test]
    public async Task Handle_ValidRequest_ShouldCreateCheckoutSession()
    {
        var subscriptionTier = SubscriptionTier.Standard;
        var userId = _userServiceMock.Object.UserId!;
        var user = IdentityUser.Create("Test User", "testuser@test.com", new Password("test123!"));

        _identityUserRepositoryMock.Setup(x => x.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _stripeServiceMock.Setup(x => x.CreateCheckoutSessionAsync(user.Id, subscriptionTier, user.Email.Value))
            .ReturnsAsync("https://checkout.stripe.com/test");

        var result = await CreateHandler().Handle(new CreateCheckoutSessionCommand(subscriptionTier), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value).IsEqualTo("https://checkout.stripe.com/test");
        _stripeServiceMock.Verify(x => x.CreateCheckoutSessionAsync(user.Id, subscriptionTier, user.Email.Value), Times.Once);
    }

    [Test]
    public async Task Handle_InvalidUser_ShouldReturnNotFound()
    {
        var userId = _userServiceMock.Object.UserId!;

        _identityUserRepositoryMock.Setup(x => x.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((IdentityUser?)null);

        var result = await CreateHandler().Handle(new CreateCheckoutSessionCommand(SubscriptionTier.Standard), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.StatusCode).IsEqualTo(404);
        VerifyNoCheckout(_stripeServiceMock);
    }

    [Test]
    public async Task Handle_FreeTierRequested_ShouldReturnBadRequest()
    {
        var result = await CreateHandler().Handle(new CreateCheckoutSessionCommand(SubscriptionTier.Free), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.StatusCode).IsEqualTo(400);
        VerifyNoCheckout(_stripeServiceMock);
    }

    [Test]
    public async Task Handle_UserAlreadySubscribed_ShouldReturnBadRequest()
    {
        var userId = _userServiceMock.Object.UserId!;
        var user = IdentityUser.Create("Test User", "testuser@test.com", new Password("test123!"));
        user.UpdateSubscription(user.Subscription.UpdateToPaidTier(SubscriptionTier.Standard, "cus_1", "sub_1",
            DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow.AddMonths(1), "active"));

        _identityUserRepositoryMock.Setup(x => x.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var result = await CreateHandler().Handle(new CreateCheckoutSessionCommand(SubscriptionTier.Premium), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsFalse();
        await Assert.That(result.StatusCode).IsEqualTo(400);
        VerifyNoCheckout(_stripeServiceMock);
    }

    [Test]
    public async Task Handle_UserWithCanceledSubscription_ShouldAllowNewCheckout()
    {
        var userId = _userServiceMock.Object.UserId!;
        var user = IdentityUser.Create("Test User", "testuser@test.com", new Password("test123!"));
        user.UpdateSubscription(user.Subscription.Cancel("cus_1", DateTime.UtcNow, "canceled"));

        _identityUserRepositoryMock.Setup(x => x.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _stripeServiceMock.Setup(x => x.CreateCheckoutSessionAsync(user.Id, SubscriptionTier.Premium, It.IsAny<string>()))
            .ReturnsAsync("https://checkout.stripe.com/test");

        var result = await CreateHandler().Handle(new CreateCheckoutSessionCommand(SubscriptionTier.Premium), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
        _stripeServiceMock.Verify(x => x.CreateCheckoutSessionAsync(user.Id, SubscriptionTier.Premium, It.IsAny<string>()), Times.Once);
    }
}

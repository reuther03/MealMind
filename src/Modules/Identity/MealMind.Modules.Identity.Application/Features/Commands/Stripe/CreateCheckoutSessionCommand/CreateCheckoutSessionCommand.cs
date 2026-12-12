using MealMind.Modules.Identity.Application.Abstractions.Database;
using MealMind.Modules.Identity.Application.Abstractions.Services;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Enums;
using MealMind.Shared.Abstractions.QueriesAndCommands.Commands;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Result;

namespace MealMind.Modules.Identity.Application.Features.Commands.Stripe.CreateCheckoutSessionCommand;

public record CreateCheckoutSessionCommand(SubscriptionTier SubscriptionTier) : ICommand<string>
{
    public sealed class Handler : ICommandHandler<CreateCheckoutSessionCommand, string>
    {
        private readonly IStripeService _stripeService;
        private readonly IUserService _userService;
        private readonly IIdentityUserRepository _identityUserRepository;

        public Handler(IStripeService stripeService, IUserService userService, IIdentityUserRepository identityUserRepository)
        {
            _stripeService = stripeService;
            _userService = userService;
            _identityUserRepository = identityUserRepository;
        }

        public async Task<Result<string>> Handle(CreateCheckoutSessionCommand command, CancellationToken cancellationToken)
        {
            if (command.SubscriptionTier is not (SubscriptionTier.Standard or SubscriptionTier.Premium))
                return Result<string>.BadRequest("Choose the Standard or Premium plan.");

            if (_userService.UserId is null)
                return Result<string>.Unauthorized("User is not authenticated.");

            var user = await _identityUserRepository.GetByIdAsync(_userService.UserId, cancellationToken);
            if (user is null)
                return Result<string>.NotFound("User not found.");

            // A second checkout would start a second, parallel Stripe subscription (double billing).
            // Changing or canceling an existing plan goes through the billing portal.
            if (user.Subscription.Tier != SubscriptionTier.Free || user.Subscription.StripeSubscriptionId is not null)
                return Result<string>.BadRequest("You already have an active subscription. Manage it from the billing page.");

            var url = await _stripeService.CreateCheckoutSessionAsync(user.Id, command.SubscriptionTier, user.Email.Value);

            return Result.Ok(url);
        }
    }
}
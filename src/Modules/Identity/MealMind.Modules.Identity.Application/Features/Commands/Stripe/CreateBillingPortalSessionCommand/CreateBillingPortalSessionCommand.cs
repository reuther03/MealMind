using MealMind.Modules.Identity.Application.Abstractions.Database;
using MealMind.Modules.Identity.Application.Abstractions.Services;
using MealMind.Shared.Abstractions.QueriesAndCommands.Commands;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Result;

namespace MealMind.Modules.Identity.Application.Features.Commands.Stripe.CreateBillingPortalSessionCommand;

/// <summary>Link to the Stripe Customer Portal: cancel the subscription, change the card, download invoices.</summary>
public record CreateBillingPortalSessionCommand : ICommand<string>
{
    public sealed class Handler : ICommandHandler<CreateBillingPortalSessionCommand, string>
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

        public async Task<Result<string>> Handle(CreateBillingPortalSessionCommand command, CancellationToken cancellationToken)
        {
            if (_userService.UserId is null)
                return Result<string>.Unauthorized("User is not authenticated.");

            var user = await _identityUserRepository.GetByIdAsync(_userService.UserId, cancellationToken);
            if (user is null)
                return Result<string>.NotFound("User not found.");

            // The Stripe customer is created by the first checkout, so a user who never paid has no billing account.
            if (string.IsNullOrEmpty(user.Subscription.StripeCustomerId))
                return Result<string>.BadRequest("You don't have a billing account yet.");

            var url = await _stripeService.CreateBillingPortalSessionAsync(user.Subscription.StripeCustomerId);
            return Result.Ok(url);
        }
    }
}

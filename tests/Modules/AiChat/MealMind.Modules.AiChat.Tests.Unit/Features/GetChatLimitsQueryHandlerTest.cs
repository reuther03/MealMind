using MealMind.Modules.AiChat.Application.Abstractions.Database;
using MealMind.Modules.AiChat.Application.Features.Queries.GetChatLimitsQuery;
using MealMind.Modules.AiChat.Domain.AiChatUser;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;
using MealMind.Shared.Abstractions.Services;
using MealMind.Shared.Contracts.Dto.AiChat;
using Moq;

namespace MealMind.Modules.AiChat.Tests.Unit.Features;

public class GetChatLimitsQueryHandlerTest
{
    [Test]
    [Arguments(1, true)]
    [Arguments(2, false)]
    public async Task Handle_FreePlan_ShouldAllowNewConversationOnlyBelowLimit(int activeConversations, bool canStart)
    {
        var user = AiChatUser.Create(UserId.New());

        var userServiceMock = new Mock<IUserService>();
        userServiceMock.Setup(x => x.UserId).Returns(user.Id);
        var repositoryMock = new Mock<IAiChatUserRepository>();
        repositoryMock.Setup(x => x.GetByUserIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var conversationRepositoryMock = new Mock<IConversationRepository>();
        conversationRepositoryMock.Setup(x => x.CountAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(activeConversations);

        var result = await new GetChatLimitsQuery.Handler(repositoryMock.Object, conversationRepositoryMock.Object, userServiceMock.Object)
            .Handle(new GetChatLimitsQuery(), CancellationToken.None);

        await Assert.That(result.Value).IsEqualTo(new ChatLimitsDto(activeConversations, 2, canStart));
    }
}

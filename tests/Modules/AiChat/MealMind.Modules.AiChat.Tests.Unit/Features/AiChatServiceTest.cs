using MealMind.Modules.AiChat.Infrastructure.Services.AIChatService;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Moq;

namespace MealMind.Modules.AiChat.Tests.Unit.Features;

public class AiChatServiceTest
{
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ImageRequest_ShouldSendPngMimeTypeDetectedFromContents(bool createFood)
    {
        var completion = new Mock<IChatCompletionService>();
        ChatHistory? sentHistory = null;
        var json = createFood ? """{"Name":"Rice","NutritionPer100G":{}}""" : """{"FoodName":"Rice"}""";
        completion.Setup(x => x.GetChatMessageContentsAsync(It.IsAny<ChatHistory>(), It.IsAny<PromptExecutionSettings>(),
                It.IsAny<Kernel?>(), It.IsAny<CancellationToken>()))
            .Callback<ChatHistory, PromptExecutionSettings?, Kernel?, CancellationToken>((history, _, _, _) => sentHistory = history)
            .ReturnsAsync([new ChatMessageContent(AuthorRole.Assistant, json)]);

        var service = new AiChatService(completion.Object);
        var png = TestImage.FromBytes(Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jf5sAAAAASUVORK5CYII="));

        if (createFood)
            await service.CreateFoodFromPromptAsync("Rice", png);
        else
            await service.AnalyzeImageWithPromptAsync(null, png);

        var sentImage = sentHistory!.Single(x => x.Role == AuthorRole.User).Items.OfType<ImageContent>().Single();
        await Assert.That(sentImage.MimeType).IsEqualTo("image/png");
    }
}

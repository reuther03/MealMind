using MealMind.Modules.AiChat.Infrastructure.Services.AIChatService;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Moq;

namespace MealMind.Modules.AiChat.Tests.Unit.Features;

public class AiChatServiceTest
{
    [Test]
    [Arguments(null, false)]
    [Arguments("  ", true)]
    [Arguments("Protein reference", false)]
    [Arguments("Protein reference", true)]
    public async Task Chat_ShouldSeparateInstructionsHistoryAndCurrentInput(string? documents, bool analyzeReport)
    {
        const string question = "najlepsze zrodlo bialka";
        const string report = "0 days logged of 7 days.";
        var completion = new Mock<IChatCompletionService>();
        ChatHistory? sent = null;
        completion.Setup(x => x.GetChatMessageContentsAsync(It.IsAny<ChatHistory>(), It.IsAny<PromptExecutionSettings>(),
                It.IsAny<Kernel?>(), It.IsAny<CancellationToken>()))
            .Callback<ChatHistory, PromptExecutionSettings?, Kernel?, CancellationToken>((history, _, _, _) => sent = history)
            .ReturnsAsync([new ChatMessageContent(AuthorRole.Assistant,
                """{"title":"Białko","paragraphs":["Jajka"],"keyPoints":[]}""")]);
        var service = new AiChatService(completion.Object);
        List<ChatMessageContent> previous = [new(AuthorRole.User, "Hi"), new(AuthorRole.Assistant, "Hello")];

        var result = analyzeReport
            ? await service.GenerateStructuredResponseWithNutritionSummaryAsync(question, documents, report, previous, 200)
            : await service.GenerateStructuredResponseAsync(question, documents, previous, 200);

        await Assert.That(result.Title).IsEqualTo("Białko");
        await Assert.That(previous.Count).IsEqualTo(2);
        await Assert.That(sent!.Count).IsEqualTo(4);
        await Assert.That(sent[0].Role).IsEqualTo(AuthorRole.System);
        var instructions = sent[0].Content!;
        await Assert.That(instructions.Contains(question)).IsFalse();
        await Assert.That(instructions.Contains(report)).IsFalse();
        await Assert.That(instructions.Contains("Protein reference")).IsFalse();
        await Assert.That(instructions.Contains("Missing days")).IsEqualTo(analyzeReport);
        var hasReferences = !string.IsNullOrWhiteSpace(documents);
        await Assert.That(instructions.Contains("Prefer relevant facts")).IsEqualTo(hasReferences);
        await Assert.That(instructions.Contains("Answer using established general knowledge")).IsEqualTo(!hasReferences);
        await Assert.That(sent[1].Content).IsEqualTo("Hi");
        await Assert.That(sent[2].Content).IsEqualTo("Hello");
        await Assert.That(sent[3].Role).IsEqualTo(AuthorRole.User);
        using var input = System.Text.Json.JsonDocument.Parse(sent[3].Content!);
        var root = input.RootElement;
        await Assert.That(root.GetProperty("question").GetString()).IsEqualTo(question);
        await Assert.That(root.TryGetProperty("references", out var sources)).IsEqualTo(hasReferences);
        if (hasReferences)
            await Assert.That(sources.GetString()).IsEqualTo(documents);
        await Assert.That(root.TryGetProperty("nutritionReport", out var summary)).IsEqualTo(analyzeReport);
        if (analyzeReport)
            await Assert.That(summary.GetString()).IsEqualTo(report);
    }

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

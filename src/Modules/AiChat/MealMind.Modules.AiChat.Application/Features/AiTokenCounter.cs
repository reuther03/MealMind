using SharpToken;

namespace MealMind.Modules.AiChat.Application.Features;

internal static class AiTokenCounter
{
    private static readonly GptEncoding Encoding = GptEncoding.GetEncoding("o200k_base");

    public const string PromptLimitMessage = "Prompt exceeds the token limit.";

    public static int Count(string text) => Encoding.CountTokens(text);
}

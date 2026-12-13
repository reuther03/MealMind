using System.Text.Encodings.Web;
using System.Text.Json;

namespace MealMind.Modules.AiChat.Application.Features;

internal static class AssistantResponseJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
}

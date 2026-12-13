using Microsoft.AspNetCore.Http;

namespace MealMind.Modules.AiChat.Application.Features;

public static class ImageUpload
{
    public const int MaxImageBytes = 8 * 1024 * 1024;
    public const int MaxRequestBytes = MaxImageBytes + 1024 * 1024;

    public static async Task<string?> GetValidationErrorAsync(IFormFile image, CancellationToken cancellationToken)
    {
        if (image.Length == 0)
            return "Image is empty.";

        if (image.Length > MaxImageBytes)
            return "Image must be 8 MB or smaller.";

        await using var stream = image.OpenReadStream();
        var header = new byte[8];
        var bytesRead = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);

        return DetectMimeType(header.AsSpan(0, bytesRead)) is null
            ? "Image must be a JPEG or PNG."
            : null;
    }

    public static string? DetectMimeType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
            return "image/jpeg";

        if (bytes.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
            return "image/png";

        return null;
    }
}

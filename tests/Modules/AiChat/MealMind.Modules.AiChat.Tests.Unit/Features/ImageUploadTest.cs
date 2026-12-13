using MealMind.Modules.AiChat.Application.Features;

namespace MealMind.Modules.AiChat.Tests.Unit.Features;

public class ImageUploadTest
{
    [Test]
    [Arguments(8 * 1024 * 1024, true)]
    [Arguments(8 * 1024 * 1024 + 1, false)]
    public async Task GetValidationErrorAsync_ShouldEnforceEightMegabyteLimit(int size, bool isValid)
    {
        var bytes = new byte[size];
        bytes[0] = 0xFF;
        bytes[1] = 0xD8;
        bytes[2] = 0xFF;

        var error = await ImageUpload.GetValidationErrorAsync(TestImage.FromBytes(bytes), CancellationToken.None);

        await Assert.That(error is null).IsEqualTo(isValid);
    }

    [Test]
    [Arguments("FFD8FF", "image/jpeg")]
    [Arguments("89504E470D0A1A0A", "image/png")]
    [Arguments("FFD8", null)]
    [Arguments("89504E470D0A1A", null)]
    public async Task DetectMimeType_ShouldMatchCompleteSignature(string hexBytes, string? mimeType)
    {
        var bytes = Convert.FromHexString(hexBytes);
        await Assert.That(ImageUpload.DetectMimeType(bytes)).IsEqualTo(mimeType);

        var error = await ImageUpload.GetValidationErrorAsync(TestImage.FromBytes(bytes), CancellationToken.None);
        await Assert.That(error is null).IsEqualTo(mimeType is not null);
    }
}

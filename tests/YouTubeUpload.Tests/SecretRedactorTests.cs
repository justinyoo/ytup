using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Tests;

public sealed class SecretRedactorTests
{
    [Theory]
    [InlineData("Authorization: Bearer ya29.a0AfB_abc-DEF.ghi", "ya29.a0AfB_abc-DEF.ghi")]
    [InlineData("refresh failed for 1//0gABCdefGHIjkl-MNO_pqr", "1//0gABCdefGHIjkl-MNO_pqr")]
    [InlineData("client_secret=GOCSPX-AbCdEf_123-xyz", "GOCSPX-AbCdEf_123-xyz")]
    [InlineData("GET /authorize/?code=4/0AeanS0abcdefghijklmnop&scope=x", "4/0AeanS0abcdefghijklmnop")]
    [InlineData("{\"access_token\": \"opaque-token-value\", \"expires_in\": 3599}", "opaque-token-value")]
    [InlineData("https://www.googleapis.com/upload/youtube/v3/videos?uploadType=resumable&upload_id=ADPycdv-SESSION", "ADPycdv-SESSION")]
    public void Redact_MasksSecretShapedValues(string text, string secret)
    {
        var redacted = SecretRedactor.Redact(text);

        Assert.DoesNotContain(secret, redacted);
        Assert.Contains("***", redacted);
    }

    [Fact]
    public void Redact_LeavesOrdinaryTextAlone()
    {
        const string text = "videos.insert failed (403 quotaExceeded): The request cannot be completed. Video 4/10 uploaded.";

        Assert.Equal(text, SecretRedactor.Redact(text));
    }
}

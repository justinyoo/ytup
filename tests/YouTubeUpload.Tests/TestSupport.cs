using System.Text;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Tests;

/// <summary>A temporary folder with an app folder and helpers for creating input files.</summary>
internal sealed class TestWorkspace : IDisposable
{
    public static readonly byte[] PngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public TestWorkspace()
    {
        Root = Path.Combine(Path.GetTempPath(), "yun-tests-" + Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(Root);
        Paths = new AppPaths(Path.Combine(Root, "apphome"));
    }

    public string Root { get; }

    public AppPaths Paths { get; }

    public string ClientSecretPath => Paths.DefaultClientSecretPath;

    public InputFileGuard Guard => new(Paths, ClientSecretPath);

    public string PathOf(string relative) => Path.Combine(Root, relative);

    public string WriteBytes(string relative, byte[] content)
    {
        var path = PathOf(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
        return path;
    }

    public string WriteText(string relative, string content) => WriteBytes(relative, Encoding.UTF8.GetBytes(content));

    public string CreateVideo(string relative = "talk.mp4", int length = 4096) =>
        WriteBytes(relative, Enumerable.Range(0, length).Select(i => (byte)(i % 251)).ToArray());

    public string CreatePng(string relative = "thumb.png", int length = 128)
    {
        // Extending the file instead of writing every byte keeps large thumbnails cheap; the rest reads as zeros.
        var path = WriteBytes(relative, PngHeader);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Write);
        stream.SetLength(Math.Max(length, PngHeader.Length));
        return path;
    }

    public string CreateCaption(string relative = "ko.srt") =>
        WriteText(relative, "1\n00:00:01,000 --> 00:00:02,000\n안녕하세요\n");

    public string CreateClientSecret(string clientSecret = "GOCSPX-test-secret-value") =>
        WriteClientSecret(Path.GetRelativePath(Root, ClientSecretPath), "123-abc.apps.googleusercontent.com", clientSecret);

    /// <summary>Writes a Desktop app OAuth client file, like the one Google Cloud Console downloads.</summary>
    public string WriteClientSecret(string relative, string clientId, string clientSecret) =>
        WriteText(relative, $$$"""{"installed":{"client_id":"{{{clientId}}}","client_secret":"{{{clientSecret}}}","redirect_uris":["http://localhost"]}}""");

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}

internal sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
}

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 11, 30, 10, 0, 0, TimeSpan.FromHours(9));

    public static FakeTimeProvider Clock() => new(Now);

    public static string RepositoryRoot { get; } = FindRepositoryRoot();

    public static VideoMetadata ValidMetadata(TestWorkspace workspace) => new()
    {
        Video = workspace.CreateVideo(),
        Title = "Keynote",
    };

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ytup.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Can't find the repository root.");
    }
}

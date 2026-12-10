using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Tests;

public sealed class InputFileGuardTests : IDisposable
{
    private readonly TestWorkspace workspace = new();

    public void Dispose() => workspace.Dispose();

    [Fact]
    public void Open_ReturnsTheCheckedFileStream()
    {
        var video = workspace.CreateVideo();

        using var opened = workspace.Guard.Open(video, InputFileKind.Video);

        Assert.Equal(4096, opened.Length);

        // The final path has its symbolic links resolved; macOS's temp folder is under /var, a link to /private/var.
        var expected = OperatingSystem.IsWindows() ? Path.GetFullPath(video) : FileIdentity.ResolveRealPath(video);
        Assert.Equal(expected, FileIdentity.ToDisplayPath(opened.FinalPath), ignoreCase: OperatingSystem.IsWindows());
        Assert.Equal(0, opened.Stream.Position);
    }

    [Theory]
    [InlineData("notes.json", InputFileKind.Caption)]
    [InlineData("movie.exe", InputFileKind.Video)]
    [InlineData("image.bmp", InputFileKind.Thumbnail)]
    public void Open_UsesPerKindExtensionAllowlists(string fileName, InputFileKind kind)
    {
        var path = workspace.WriteText(fileName, "content");

        AssertRejected(InputFileProblem.ExtensionNotAllowed, () => workspace.Guard.Open(path, kind));
    }

    [Fact]
    public void Open_RejectsMissingFilesFoldersAndEmptyFiles()
    {
        var folder = Directory.CreateDirectory(workspace.PathOf("folder.mp4")).FullName;
        var empty = workspace.WriteBytes("empty.mp4", []);

        AssertRejected(InputFileProblem.NotFound, () => workspace.Guard.Open(workspace.PathOf("missing.mp4"), InputFileKind.Video));
        AssertRejected(InputFileProblem.NotAFile, () => workspace.Guard.Open(folder, InputFileKind.Video));
        AssertRejected(InputFileProblem.Empty, () => workspace.Guard.Open(empty, InputFileKind.Video));
    }

    [Fact]
    public void Open_RefusesTheClientSecretFile()
    {
        workspace.CreateClientSecret();

        AssertRejected(InputFileProblem.ProtectedFile, () => workspace.Guard.Open(workspace.ClientSecretPath, InputFileKind.Metadata));
    }

    [Fact]
    public void Open_RefusesAClientSecretFileOutsideTheAppFolder()
    {
        var secret = workspace.WriteText(Path.Combine("secrets", "client_secret.json"), "{}");
        var guard = new InputFileGuard(workspace.Paths, secret);

        AssertRejected(InputFileProblem.ProtectedFile, () => guard.Open(secret, InputFileKind.Metadata));
    }

    [Fact]
    public void Open_RefusesEveryFileInTheAppFolderEvenWithAnAllowedExtension()
    {
        var disguised = workspace.WriteText(Path.Combine("apphome", "tokens", "token.srt"), "secret");

        AssertRejected(InputFileProblem.ProtectedFile, () => workspace.Guard.Open(disguised, InputFileKind.Caption));
    }

    [Theory]
    [InlineData(".")]
    [InlineData(" ")]
    [InlineData(". .")]
    public void Open_RefusesTheClientSecretReachedThroughTrailingDotsOrSpaces(string suffix)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows strips trailing dots and spaces from path names.");
        workspace.CreateClientSecret();

        AssertRejected(InputFileProblem.ProtectedFile, () => workspace.Guard.Open(workspace.ClientSecretPath + suffix, InputFileKind.Metadata));
    }

    [Fact]
    public void Open_RefusesTheClientSecretReachedThroughAn83ShortName()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "8.3 short names exist only on Windows.");
        workspace.CreateClientSecret();
        var shortPath = GetShortPath(workspace.ClientSecretPath);
        Assert.SkipWhen(
            shortPath is null || string.Equals(Path.GetFileName(shortPath), "client_secret.json", StringComparison.OrdinalIgnoreCase),
            "8.3 short names are disabled on this volume.");

        AssertRejected(InputFileProblem.ProtectedFile, () => workspace.Guard.Open(shortPath!, InputFileKind.Metadata));
    }

    [Fact]
    public void Open_RefusesTheClientSecretReachedThroughAJunction()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Junctions exist only on Windows.");
        workspace.CreateClientSecret();
        var junction = workspace.PathOf("innocent-folder");
        RunCmd($"mklink /J \"{junction}\" \"{workspace.Paths.Root}\"");

        AssertRejected(InputFileProblem.ProtectedFile, () => workspace.Guard.Open(Path.Combine(junction, "client_secret.json"), InputFileKind.Metadata));
    }

    [Fact]
    public void Open_RefusesATokenFileReachedThroughASymbolicLinkWithAnAllowedExtension()
    {
        var token = workspace.WriteText(Path.Combine("apphome", "tokens", "token-0123.bin"), "secret");
        var link = workspace.PathOf("captions.srt");
        try
        {
            File.CreateSymbolicLink(link, token);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Creating symbolic links needs Developer Mode or elevation on Windows.");
        }

        AssertRejected(InputFileProblem.ProtectedFile, () => workspace.Guard.Open(link, InputFileKind.Caption));
    }

    [Fact]
    public void Open_RefusesTheClientSecretReachedThroughAHardLink()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Hard links are detected by file ID on Windows.");
        var secret = workspace.WriteText(Path.Combine("secrets", "client_secret.json"), "{}");
        var link = workspace.PathOf("innocent.srt");
        Assert.SkipUnless(CreateHardLink(link, secret, 0), "Hard links aren't supported on this volume.");
        var guard = new InputFileGuard(workspace.Paths, secret);

        AssertRejected(InputFileProblem.ProtectedFile, () => guard.Open(link, InputFileKind.Caption));
    }

    [Fact]
    public void Inspect_ReturnsAFingerprintThatChangesWhenTheFileChanges()
    {
        var video = workspace.CreateVideo();
        var before = workspace.Guard.Inspect(video, InputFileKind.Video);

        File.AppendAllText(video, "more");
        File.SetLastWriteTimeUtc(video, DateTime.UtcNow.AddMinutes(1));
        var after = workspace.Guard.Inspect(video, InputFileKind.Video);

        Assert.NotEqual(before.Fingerprint, after.Fingerprint);
    }

    private static void AssertRejected(InputFileProblem expected, Func<OpenedInputFile> open)
    {
        var exception = Assert.Throws<InputFileRejectedException>(() => open().Dispose());
        Assert.Equal(expected, exception.Problem);
    }

    private static string? GetShortPath(string path)
    {
        var buffer = new StringBuilder(1024);
        return GetShortPathName(path, buffer, buffer.Capacity) == 0 ? null : buffer.ToString();
    }

    private static void RunCmd(string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/d /c {arguments}")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        })!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetShortPathNameW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetShortPathName(string longPath, StringBuilder shortPath, int bufferLength);

    [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLink(string fileName, string existingFileName, nint securityAttributes);
}

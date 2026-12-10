using System.Diagnostics;
using System.Text;
using YouTubeUpload.Core;
using YouTubeUpload.Core.Metadata;

namespace YouTubeUpload.Cli.Interactive;

public interface IDescriptionEditor
{
    /// <summary>Lets the user edit <paramref name="initialText"/> and returns the result, or <see langword="null"/> if editing failed.</summary>
    Task<string?> EditAsync(string initialText, CancellationToken cancellationToken);
}

/// <summary>
/// Opens <c>$VISUAL</c>, then <c>$EDITOR</c>, then Notepad on Windows (<c>nano</c>, then <c>vi</c>, elsewhere) on a temporary file
/// in the user's temp folder, and deletes the file afterwards. Editors are started by absolute path, never from the current folder.
/// Cancellation stops waiting but leaves the editor open.
/// </summary>
/// <param name="waitForUser">
/// Called when the editor returns almost immediately, which happens when it hands the file to an already running window
/// (tabbed Notepad, or VS Code without --wait). It should wait until the user confirms they saved the file.
/// </param>
internal sealed class ExternalDescriptionEditor(Func<string, string?> getEnvironmentVariable, Func<CancellationToken, Task> waitForUser) : IDescriptionEditor
{
    private static readonly TimeSpan HandOffThreshold = TimeSpan.FromSeconds(2);

    public async Task<string?> EditAsync(string initialText, CancellationToken cancellationToken)
    {
        var directory = Path.GetTempPath();
        var path = Path.Combine(directory, $"{AppInfo.Name}-description-{Guid.NewGuid():N}.txt");
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            using (var writer = new StreamWriter(path, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), options))
            {
                writer.Write(initialText);
            }

            var startInfo = CreateStartInfo(path);
            if (startInfo is null)
            {
                return null;
            }

            startInfo.WorkingDirectory = directory;
            var stopwatch = Stopwatch.StartNew();
            using (var process = Process.Start(startInfo))
            {
                if (process is null)
                {
                    return null;
                }

                await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

                // Ctrl+C can also end an editor that shares the terminal; report that as cancellation, not as a failed edit.
                cancellationToken.ThrowIfCancellationRequested();
                if (process.ExitCode != 0)
                {
                    return null;
                }
            }

            if (stopwatch.Elapsed < HandOffThreshold)
            {
                await waitForUser(cancellationToken).ConfigureAwait(false);
            }

            return MetadataValidator.NormalizeText(await File.ReadAllTextAsync(path, Encoding.UTF8, cancellationToken).ConfigureAwait(false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
        finally
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private ProcessStartInfo? CreateStartInfo(string path)
    {
        var editor = getEnvironmentVariable("VISUAL");
        if (string.IsNullOrWhiteSpace(editor))
        {
            editor = getEnvironmentVariable("EDITOR");
        }

        if (OperatingSystem.IsWindows())
        {
            if (string.IsNullOrWhiteSpace(editor))
            {
                return new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "notepad.exe")) { ArgumentList = { path }, UseShellExecute = false };
            }

            // The setting may carry arguments, such as "code --wait", so cmd.exe runs it. The temporary path is ours.
            // NoDefaultCurrentDirectoryInExePath stops cmd.exe from finding the editor in the current folder first.
            // A new process group keeps Ctrl+C away from cmd.exe and the editor. Otherwise, for a batch file editor such as
            // code.cmd, cmd.exe would stay behind after we stop and ask "Terminate batch job (Y/N)?".
            var shell = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), $"/d /s /c \"{editor} \"{path}\"\"")
            {
                UseShellExecute = false,
                CreateNewProcessGroup = true,
            };
            shell.Environment["NoDefaultCurrentDirectoryInExePath"] = "1";
            return shell;
        }

        if (string.IsNullOrWhiteSpace(editor))
        {
            var fallback = FindOnPath("nano") ?? FindOnPath("vi");
            return fallback is null ? null : new ProcessStartInfo(fallback) { ArgumentList = { path }, UseShellExecute = false };
        }

        return new ProcessStartInfo("/bin/sh") { ArgumentList = { "-c", editor + " \"$1\"", "sh", path }, UseShellExecute = false };
    }

    /// <summary>Searches only absolute PATH entries, so a relative entry such as "." can't pick up a planted binary.</summary>
    private string? FindOnPath(string executable) =>
        (getEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(Path.IsPathFullyQualified)
            .Select(directory => Path.Combine(directory, executable))
            .FirstOrDefault(File.Exists);
}

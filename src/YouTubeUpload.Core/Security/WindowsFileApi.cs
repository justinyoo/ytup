using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace YouTubeUpload.Core.Security;

/// <summary>Windows file APIs used to identify the file behind an open handle.</summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class WindowsFileApi
{
    private const int FileIdInfoClass = 18;
    private const uint FileNameNormalized = 0;
    private const uint FileReadAttributes = 0x80;
    private const uint FileShareAll = 0x1 | 0x2 | 0x4;
    private const uint OpenExisting = 3;
    private const uint FileFlagBackupSemantics = 0x02000000;

    /// <summary>Returns the normalized final path (for example <c>\\?\C:\Users\me\file.txt</c>) of an open handle.</summary>
    public static string? GetFinalPath(SafeFileHandle handle)
    {
        var buffer = new char[512];
        while (true)
        {
            uint length;
            fixed (char* pointer = buffer)
            {
                length = GetFinalPathNameByHandle(handle, pointer, (uint)buffer.Length, FileNameNormalized);
            }

            if (length == 0)
            {
                return null;
            }

            if (length < buffer.Length)
            {
                return new string(buffer, 0, (int)length);
            }

            buffer = new char[length + 1];
        }
    }

    /// <summary>Returns the volume serial number and 128-bit file ID (works on NTFS and ReFS).</summary>
    public static bool TryGetFileId(SafeFileHandle handle, out ulong volumeSerialNumber, out ulong fileIdLow, out ulong fileIdHigh)
    {
        FileIdInfo info;
        if (GetFileInformationByHandleEx(handle, FileIdInfoClass, &info, (uint)sizeof(FileIdInfo)))
        {
            volumeSerialNumber = info.VolumeSerialNumber;
            fileIdLow = info.FileIdLow;
            fileIdHigh = info.FileIdHigh;
            return true;
        }

        volumeSerialNumber = fileIdLow = fileIdHigh = 0;
        return false;
    }

    public static string? TryGetDirectoryFinalPath(string directory)
    {
        var path = Path.GetFullPath(directory);
        if (path.Length >= 248 && !path.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            path = path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + path[2..] : @"\\?\" + path;
        }

        using var handle = CreateFile(path, FileReadAttributes, FileShareAll, 0, OpenExisting, FileFlagBackupSemantics, 0);
        return handle.IsInvalid ? null : GetFinalPath(handle);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileIdInfo
    {
        public ulong VolumeSerialNumber;
        public ulong FileIdLow;
        public ulong FileIdHigh;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", SetLastError = true)]
    private static partial uint GetFinalPathNameByHandle(SafeFileHandle hFile, char* lpszFilePath, uint cchFilePath, uint dwFlags);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileInformationByHandleEx(SafeFileHandle hFile, int fileInformationClass, void* lpFileInformation, uint dwBufferSize);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string lpFileName, uint dwDesiredAccess, uint dwShareMode, nint lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, nint hTemplateFile);
}

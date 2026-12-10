using System.Reflection;

namespace YouTubeUpload.Core;

/// <summary>
/// Names derived from the <c>AppName</c> and <c>CommandName</c> MSBuild properties (see Directory.Build.props).
/// </summary>
public static class AppInfo
{
    /// <summary>The product name, such as <c>youtube-upload-net</c>: package ID, schema file, and DPAPI entropy.</summary>
    public static string Name { get; } = GetMetadata("AppName");

    /// <summary>The command users type, such as <c>ytup</c>. Use it in hints like "Run 'ytup auth login'".</summary>
    public static string CommandName { get; } = GetMetadata("CommandName");

    /// <summary>The app folder's name in the user's home directory, such as <c>.ytup</c>.</summary>
    public static string AppFolderName => "." + CommandName;

    public static string Version { get; } = GetVersion();

    /// <summary>Environment variable prefix, matching the command and app folder: <c>YTUP</c> for <c>ytup</c>.</summary>
    public static string EnvironmentVariablePrefix { get; } =
        CommandName.ToUpperInvariant().Replace('-', '_').Replace('.', '_');

    /// <summary>Overrides the per-user app folder. Must be an absolute path.</summary>
    public static string HomeEnvironmentVariable => EnvironmentVariablePrefix + "_HOME";

    /// <summary>Overrides the location of client_secret.json.</summary>
    public static string ClientSecretEnvironmentVariable => EnvironmentVariablePrefix + "_CLIENT_SECRET";

    public static string SchemaFileName => Name + ".schema.json";

    private static string GetMetadata(string key) =>
        typeof(AppInfo).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == key)?.Value
        ?? throw new InvalidOperationException($"The {key} assembly metadata is missing.");

    private static string GetVersion()
    {
        var informational = typeof(AppInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrEmpty(informational))
        {
            return "0.0.0";
        }

        var plus = informational.IndexOf('+', StringComparison.Ordinal);
        return plus < 0 ? informational : informational[..plus];
    }
}

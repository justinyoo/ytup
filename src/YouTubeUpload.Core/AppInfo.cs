using System.Reflection;

namespace YouTubeUpload.Core;

/// <summary>
/// Names derived from the single <c>AppName</c> MSBuild property (see Directory.Build.props).
/// </summary>
public static class AppInfo
{
    /// <summary>
    /// The tool's name, <c>ytup</c>: the package ID, the command in hints like "Run 'ytup auth login'", the schema file name, and
    /// the DPAPI entropy.
    /// </summary>
    public static string Name { get; } = GetMetadata("AppName");

    /// <summary>The settings folder's name in the user's home directory, such as <c>.ytup</c>.</summary>
    public static string AppFolderName => "." + Name;

    public static string Version { get; } = GetVersion();

    /// <summary>Environment variable prefix: <c>YTUP</c> for <c>ytup</c>.</summary>
    public static string EnvironmentVariablePrefix { get; } =
        Name.ToUpperInvariant().Replace('-', '_').Replace('.', '_');

    /// <summary>Overrides the per-user app folder. Must be an absolute path.</summary>
    public static string HomeEnvironmentVariable => EnvironmentVariablePrefix + "_HOME";

    /// <summary>Overrides the location of client_secret.json.</summary>
    public static string ClientSecretEnvironmentVariable => EnvironmentVariablePrefix + "_CLIENT_SECRET";

    /// <summary>Overrides the active profile for a shell.</summary>
    public static string ProfileEnvironmentVariable => EnvironmentVariablePrefix + "_PROFILE";

    public static string SchemaFileName => Name + ".schema.json";

    public static string PlaylistSchemaFileName => Name + "-playlist.schema.json";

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

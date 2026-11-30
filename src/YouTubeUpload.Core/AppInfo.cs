using System.Reflection;

namespace YouTubeUpload.Core;

/// <summary>
/// Names derived from the single <c>AppName</c> MSBuild property (see Directory.Build.props).
/// </summary>
public static class AppInfo
{
    public static string Name { get; } =
        typeof(AppInfo).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "AppName")?.Value
        ?? throw new InvalidOperationException("The AppName assembly metadata is missing.");

    public static string Version { get; } = GetVersion();

    /// <summary>Environment variable prefix, for example <c>YOUTUBE_UPLOAD_NET</c>.</summary>
    public static string EnvironmentVariablePrefix { get; } =
        Name.ToUpperInvariant().Replace('-', '_').Replace('.', '_');

    /// <summary>Overrides the per-user app folder. Must be an absolute path.</summary>
    public static string HomeEnvironmentVariable => EnvironmentVariablePrefix + "_HOME";

    /// <summary>Overrides the location of client_secret.json.</summary>
    public static string ClientSecretEnvironmentVariable => EnvironmentVariablePrefix + "_CLIENT_SECRET";

    public static string SchemaFileName => Name + ".schema.json";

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

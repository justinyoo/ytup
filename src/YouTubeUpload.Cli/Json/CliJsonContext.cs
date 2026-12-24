using System.Text.Json.Serialization;

namespace YouTubeUpload.Cli.Json;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true)]
[JsonSerializable(typeof(CliJsonErrorResponse))]
[JsonSerializable(typeof(AuthStatusJsonResponse))]
[JsonSerializable(typeof(AuthListJsonResponse))]
[JsonSerializable(typeof(AuthInitJsonResponse))]
[JsonSerializable(typeof(AuthLoginJsonResponse))]
[JsonSerializable(typeof(AuthSwitchJsonResponse))]
[JsonSerializable(typeof(AuthLogoutJsonResponse))]
[JsonSerializable(typeof(AuthRemoveJsonResponse))]
[JsonSerializable(typeof(DefaultsShowJsonResponse))]
[JsonSerializable(typeof(DefaultsSetJsonResponse))]
[JsonSerializable(typeof(DefaultsClearJsonResponse))]
[JsonSerializable(typeof(ValidateJsonResponse))]
[JsonSerializable(typeof(UploadJsonResponse))]
[JsonSerializable(typeof(UpdateJsonResponse))]
[JsonSerializable(typeof(PlaylistListJsonResponse))]
[JsonSerializable(typeof(PlaylistShowJsonResponse))]
[JsonSerializable(typeof(PlaylistCreateJsonResponse))]
[JsonSerializable(typeof(PlaylistUpdateJsonResponse))]
[JsonSerializable(typeof(PlaylistItemsMutationJsonResponse))]
internal sealed partial class CliJsonContext : JsonSerializerContext;

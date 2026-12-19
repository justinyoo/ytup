using System.Text.Json.Serialization;

namespace YouTubeUpload.Core.Profiles;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true)]
[JsonSerializable(typeof(AppConfig))]
[JsonSerializable(typeof(ProfileRecord))]
internal sealed partial class ProfileJsonContext : JsonSerializerContext;

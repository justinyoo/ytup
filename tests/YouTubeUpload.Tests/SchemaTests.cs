using YouTubeUpload.Core;
using YouTubeUpload.Core.Metadata;

namespace YouTubeUpload.Tests;

public sealed class SchemaTests
{
    [Fact]
    public void CommittedSchema_MatchesTheModel()
    {
        var committed = File.ReadAllText(Path.Combine(TestData.RepositoryRoot, "schemas", AppInfo.SchemaFileName)).ReplaceLineEndings("\n");

        Assert.True(
            committed == MetadataSchema.CreateJson(),
            $"schemas/{AppInfo.SchemaFileName} is out of date. Regenerate it with: dotnet run --project src/YouTubeUpload.Cli -- schema --output schemas/{AppInfo.SchemaFileName}");
    }

    [Fact]
    public void Schema_RejectsUnknownPropertiesAndDescribesLimits()
    {
        var schema = MetadataSchema.Create();
        var properties = schema["properties"]!.AsObject();

        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        Assert.Equal(100, properties["title"]!["maxLength"]!.GetValue<int>());
        Assert.Equal("date-time", properties["publish"]!["properties"]!["at"]!["format"]!.GetValue<string>());
        Assert.Equal(["lang", "file"], properties["captions"]!["items"]!["required"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.Contains("public", properties["publish"]!["properties"]!["privacy"]!["enum"]!.AsArray().Select(node => node?.GetValue<string>()));
        Assert.True(properties.ContainsKey("$schema"));

        var localizations = properties["localizations"]!.AsObject();
        Assert.Equal(MetadataLimits.LanguagePattern, localizations["propertyNames"]!["pattern"]!.GetValue<string>());
        var localizationEntry = localizations["additionalProperties"]!.AsObject();
        Assert.False(localizationEntry["additionalProperties"]!.GetValue<bool>());
        Assert.Equal(["title"], localizationEntry["required"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.Equal(
            ["description", "descriptionFile"],
            localizationEntry["oneOf"]!.AsArray().Select(branch => branch!["required"]![0]!.GetValue<string>()));
    }

    [Fact]
    public void CommittedPlaylistSchema_MatchesTheModel()
    {
        var committed = File.ReadAllText(Path.Combine(TestData.RepositoryRoot, "schemas", AppInfo.PlaylistSchemaFileName)).ReplaceLineEndings("\n");

        Assert.True(
            committed == MetadataSchema.CreatePlaylistJson(),
            $"schemas/{AppInfo.PlaylistSchemaFileName} is out of date. Regenerate it with: dotnet run --project src/YouTubeUpload.Cli -- schema --playlist --output schemas/{AppInfo.PlaylistSchemaFileName}");
    }

    [Fact]
    public void PlaylistSchema_RejectsUnknownPropertiesAndDescribesLimits()
    {
        var schema = MetadataSchema.CreatePlaylist();
        var properties = schema["properties"]!.AsObject();

        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        Assert.True(properties.ContainsKey("$schema"));
        Assert.False(properties.ContainsKey("tags"));
        Assert.Equal(150, properties["title"]!["maxLength"]!.GetValue<int>());
        Assert.Equal(MetadataLimits.PlaylistTitlePattern, properties["title"]!["pattern"]!.GetValue<string>());
        Assert.Contains("public", properties["privacy"]!["enum"]!.AsArray().Select(node => node?.GetValue<string>()));
        Assert.Equal(
            ["description", "descriptionFile"],
            schema["not"]!["required"]!.AsArray().Select(node => node!.GetValue<string>()));

        var localizations = properties["localizations"]!.AsObject();
        Assert.Equal(MetadataLimits.LanguagePattern, localizations["propertyNames"]!["pattern"]!.GetValue<string>());
        var localizationEntry = localizations["additionalProperties"]!.AsObject();
        Assert.False(localizationEntry["additionalProperties"]!.GetValue<bool>());
        Assert.Equal(150, localizationEntry["properties"]!["title"]!["maxLength"]!.GetValue<int>());
        Assert.Equal(["title"], localizationEntry["required"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.Equal(
            ["description", "descriptionFile"],
            localizationEntry["not"]!["required"]!.AsArray().Select(node => node!.GetValue<string>()));
    }
}

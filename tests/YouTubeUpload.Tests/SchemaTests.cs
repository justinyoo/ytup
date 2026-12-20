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
}

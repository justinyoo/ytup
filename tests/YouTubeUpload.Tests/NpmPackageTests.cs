using System.Text.Json;
using System.Xml.Linq;

namespace YouTubeUpload.Tests;

public sealed class NpmPackageTests
{
    [Fact]
    public void NpmPlatforms_MatchCliRuntimeIdentifiersAndOptionalDependencies()
    {
        var csprojPath = Path.Combine(TestData.RepositoryRoot, "src", "YouTubeUpload.Cli", "YouTubeUpload.Cli.csproj");
        var csproj = XDocument.Load(csprojPath);
        var ridText = csproj.Descendants("RuntimeIdentifiers").Select(e => e.Value).Single();
        var cliRids = ridText
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(r => !string.Equals(r, "any", StringComparison.Ordinal))
            .OrderBy(r => r, StringComparer.Ordinal)
            .ToArray();

        var platformsPath = Path.Combine(TestData.RepositoryRoot, "npm", "ytup", "lib", "platforms.json");
        using var platformsDoc = JsonDocument.Parse(File.ReadAllText(platformsPath));
        var npmEntries = platformsDoc.RootElement.EnumerateArray().ToArray();

        var npmRids = npmEntries
            .Select(e => e.GetProperty("rid").GetString()!)
            .OrderBy(r => r, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(cliRids, npmRids);

        var npmPkgNames = npmEntries
            .Select(e => e.GetProperty("pkgName").GetString()!)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        var mainPkgPath = Path.Combine(TestData.RepositoryRoot, "npm", "ytup", "package.json");
        using var mainPkgDoc = JsonDocument.Parse(File.ReadAllText(mainPkgPath));
        var root = mainPkgDoc.RootElement;

        var optionalDeps = root.GetProperty("optionalDependencies")
            .EnumerateObject()
            .Select(p => p.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(npmPkgNames, optionalDeps);

        Assert.Equal("@ytup/cli", root.GetProperty("name").GetString());
        Assert.Equal("bin/ytup.js", root.GetProperty("bin").GetProperty("ytup").GetString());
        Assert.Equal(">=22", root.GetProperty("engines").GetProperty("node").GetString());
        Assert.False(root.TryGetProperty("scripts", out _), "npm/ytup/package.json must not declare lifecycle scripts such as postinstall.");
        Assert.False(root.TryGetProperty("dependencies", out _), "npm/ytup/package.json must not declare runtime npm dependencies.");
    }
}

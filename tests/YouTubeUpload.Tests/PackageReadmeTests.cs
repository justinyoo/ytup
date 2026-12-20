using System.Text.RegularExpressions;

namespace YouTubeUpload.Tests;

public sealed partial class PackageReadmeTests
{
    [Theory]
    [InlineData("src/YouTubeUpload.Cli/README.md", "nuget.org")]
    [InlineData("npm/ytup/README.md", "npmjs.com")]
    public void PackageReadme_UsesOnlyAbsoluteHttpsUrlsOrFragments(string relativePath, string registry)
    {
        var path = Path.Combine(TestData.RepositoryRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), $"Package README is missing at {path}.");

        var content = RemoveFencedCodeBlocks(File.ReadAllText(path));
        var links = MarkdownLinkPattern().Matches(content);

        Assert.NotEmpty(links);

        foreach (Match match in links)
        {
            var target = match.Groups["target"].Value.Trim();
            Assert.True(
                target.StartsWith("https://", StringComparison.Ordinal) || target.StartsWith('#'),
                $"Package README link '{target}' in '{relativePath}' must be an absolute https:// URL or fragment so it renders on {registry}.");
        }
    }

    private static string RemoveFencedCodeBlocks(string markdown) =>
        FencedCodeBlockPattern().Replace(markdown, string.Empty);

    [GeneratedRegex(@"```[\s\S]*?```", RegexOptions.CultureInvariant)]
    private static partial Regex FencedCodeBlockPattern();

    [GeneratedRegex(@"!?\[[^\]]*\]\((?<target>[^)\s]+)(?:\s+""[^""]*"")?\)", RegexOptions.CultureInvariant)]
    private static partial Regex MarkdownLinkPattern();
}

using System.Text.RegularExpressions;

namespace YouTubeUpload.Tests;

public sealed partial class PackageReadmeTests
{
    [Fact]
    public void PackageReadme_UsesOnlyAbsoluteHttpsUrlsOrFragments()
    {
        var path = Path.Combine(TestData.RepositoryRoot, "src", "YouTubeUpload.Cli", "README.md");
        Assert.True(File.Exists(path), $"Package README is missing at {path}.");

        var content = RemoveFencedCodeBlocks(File.ReadAllText(path));
        var links = MarkdownLinkPattern().Matches(content);

        Assert.NotEmpty(links);

        foreach (Match match in links)
        {
            var target = match.Groups["target"].Value.Trim();
            Assert.True(
                target.StartsWith("https://", StringComparison.Ordinal) || target.StartsWith('#'),
                $"Package README link '{target}' must be an absolute https:// URL or fragment so it renders on nuget.org.");
        }
    }

    private static string RemoveFencedCodeBlocks(string markdown) =>
        FencedCodeBlockPattern().Replace(markdown, string.Empty);

    [GeneratedRegex(@"```[\s\S]*?```", RegexOptions.CultureInvariant)]
    private static partial Regex FencedCodeBlockPattern();

    [GeneratedRegex(@"!?\[[^\]]*\]\((?<target>[^)\s]+)(?:\s+""[^""]*"")?\)", RegexOptions.CultureInvariant)]
    private static partial Regex MarkdownLinkPattern();
}

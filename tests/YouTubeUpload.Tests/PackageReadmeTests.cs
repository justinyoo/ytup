using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace YouTubeUpload.Tests;

public sealed partial class PackageReadmeTests
{
    private const string RepoBlobPrefix = "https://github.com/justinyoo/ytup/blob/main/";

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

    [Theory]
    [InlineData("src/YouTubeUpload.Cli/README.md")]
    [InlineData("npm/ytup/README.md")]
    public void PackageReadme_RepositoryBlobLinksResolveToExistingFilesAndHeadings(string relativePath)
    {
        var path = Path.Combine(TestData.RepositoryRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        var content = RemoveFencedCodeBlocks(File.ReadAllText(path));
        var repoLinks = MarkdownLinkPattern().Matches(content)
            .Select(match => match.Groups["target"].Value.Trim())
            .Where(target => target.StartsWith(RepoBlobPrefix, StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(repoLinks);

        foreach (var target in repoLinks)
        {
            var remainder = target[RepoBlobPrefix.Length..];
            var (repoRelativePath, fragment) = SplitFragment(remainder);
            var resolved = Path.GetFullPath(Path.Combine(TestData.RepositoryRoot, repoRelativePath.Replace('/', Path.DirectorySeparatorChar)));

            Assert.True(
                File.Exists(resolved) || Directory.Exists(resolved),
                $"Package README link '{target}' in '{relativePath}' points to missing path '{repoRelativePath}'.");

            if (!string.IsNullOrEmpty(fragment) && resolved.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
            {
                var slugs = ExtractHeadingSlugs(File.ReadAllText(resolved));
                Assert.True(
                    slugs.Contains(fragment),
                    $"Package README link '{target}' in '{relativePath}' references missing heading '#{fragment}' in '{repoRelativePath}'.");
            }
        }
    }

    [Fact]
    public void Documentation_RelativeLinksResolveToExistingFilesAndHeadings()
    {
        var markdownFiles = new List<string>
        {
            Path.Combine(TestData.RepositoryRoot, "README.md"),
            Path.Combine(TestData.RepositoryRoot, "CONTRIBUTING.md"),
        };
        markdownFiles.AddRange(Directory.EnumerateFiles(
            TestData.RepositoryRoot,
            "README.*.md",
            SearchOption.TopDirectoryOnly));
        markdownFiles.AddRange(Directory.EnumerateFiles(
            Path.Combine(TestData.RepositoryRoot, "docs"),
            "*.md",
            SearchOption.AllDirectories));

        Assert.True(markdownFiles.Count > 2, "Expected Markdown files under docs/.");

        foreach (var file in markdownFiles)
        {
            var sourceRel = Path.GetRelativePath(TestData.RepositoryRoot, file);
            var content = RemoveFencedCodeBlocks(File.ReadAllText(file));
            var matches = MarkdownLinkPattern().Matches(content);

            foreach (Match match in matches)
            {
                var target = match.Groups["target"].Value.Trim();
                if (target.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                    || target.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                    || target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var (relativeTarget, fragment) = SplitFragment(target);
                var resolved = string.IsNullOrEmpty(relativeTarget)
                    ? file
                    : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, relativeTarget.Replace('/', Path.DirectorySeparatorChar)));

                Assert.True(
                    File.Exists(resolved) || Directory.Exists(resolved),
                    $"Broken relative link '{target}' in '{sourceRel}' (resolved to '{resolved}').");

                if (!string.IsNullOrEmpty(fragment) && File.Exists(resolved) && resolved.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
                {
                    var slugs = ExtractHeadingSlugs(File.ReadAllText(resolved));
                    Assert.True(
                        slugs.Contains(fragment),
                        $"Broken heading anchor '{target}' in '{sourceRel}': heading '#{fragment}' not found in '{Path.GetRelativePath(TestData.RepositoryRoot, resolved)}'.");
                }
            }
        }
    }

    [Theory]
    [InlineData("설치 없이 실행하기", "설치-없이-실행하기")]
    [InlineData("Google Cloud の設定", "google-cloud-の設定")]
    [InlineData("多语言标题与说明", "多语言标题与说明")]
    [InlineData("Configuración y opciones", "configuración-y-opciones")]
    [InlineData("Autenticação e perfis", "autenticação-e-perfis")]
    public void HeadingSlug_MatchesGitHubUnicodeSlugs(string heading, string expectedSlug)
    {
        Assert.Equal(expectedSlug, ToGitHubSlug(heading));
    }

    private static (string PathPart, string? Fragment) SplitFragment(string target)
    {
        var hashIndex = target.IndexOf('#');
        if (hashIndex < 0)
        {
            return (target, null);
        }

        return (target[..hashIndex], Uri.UnescapeDataString(target[(hashIndex + 1)..]));
    }

    private static HashSet<string> ExtractHeadingSlugs(string markdown)
    {
        var cleaned = RemoveFencedCodeBlocks(markdown);
        var slugs = new HashSet<string>(StringComparer.Ordinal);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (Match match in HeadingPattern().Matches(cleaned))
        {
            var rawHeading = match.Groups["text"].Value.Trim();
            var baseSlug = ToGitHubSlug(rawHeading);
            if (string.IsNullOrEmpty(baseSlug))
            {
                continue;
            }

            if (counts.TryGetValue(baseSlug, out var count))
            {
                counts[baseSlug] = count + 1;
                slugs.Add($"{baseSlug}-{count}");
            }
            else
            {
                counts[baseSlug] = 1;
                slugs.Add(baseSlug);
            }
        }

        return slugs;
    }

    private static string ToGitHubSlug(string heading)
    {
        // Strip inline Markdown links [text](url) -> text, HTML tags, and backticks.
        var text = InlineLinkTextPattern().Replace(heading, "${text}");
        text = HtmlTagPattern().Replace(text, string.Empty);
        text = text.Replace("`", string.Empty, StringComparison.Ordinal).Trim().ToLowerInvariant();

        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (char.IsLetterOrDigit(ch)
                || category == UnicodeCategory.NonSpacingMark
                || category == UnicodeCategory.SpacingCombiningMark
                || ch == '-'
                || ch == '_')
            {
                sb.Append(ch);
            }
            else if (ch == ' ')
            {
                sb.Append('-');
            }
        }

        return sb.ToString();
    }

    private static string RemoveFencedCodeBlocks(string markdown) =>
        FencedCodeBlockPattern().Replace(markdown, string.Empty);

    [GeneratedRegex(@"```[\s\S]*?```", RegexOptions.CultureInvariant)]
    private static partial Regex FencedCodeBlockPattern();

    [GeneratedRegex(@"!?\[[^\]]*\]\((?<target>[^)\s]+)(?:\s+""[^""]*"")?\)", RegexOptions.CultureInvariant)]
    private static partial Regex MarkdownLinkPattern();

    [GeneratedRegex(@"^#{1,6}\s+(?<text>.+?)\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex HeadingPattern();

    [GeneratedRegex(@"\[(?<text>[^\]]+)\]\([^)]+\)", RegexOptions.CultureInvariant)]
    private static partial Regex InlineLinkTextPattern();

    [GeneratedRegex(@"<[^>]+>", RegexOptions.CultureInvariant)]
    private static partial Regex HtmlTagPattern();
}

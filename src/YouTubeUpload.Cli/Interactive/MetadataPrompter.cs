using System.Globalization;
using Spectre.Console;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;
using ValidationResult = Spectre.Console.ValidationResult;

namespace YouTubeUpload.Cli.Interactive;

/// <summary>
/// Asks for metadata that no option or metadata file supplied. In guided mode (no metadata given at all) it walks through every
/// field; otherwise it asks only for the required video file and title.
/// </summary>
internal sealed class MetadataPrompter(CliEnvironment environment)
{
    private const string PrivateChoice = "Private: keep it private";
    private const string UnlistedChoice = "Unlisted: publish now, only people with the link can watch";
    private const string PublicChoice = "Public: publish now";
    private const string ScheduledChoice = "Public at a scheduled time";

    private IAnsiConsole Console => environment.Console;

    /// <returns>A metadata layer with only the prompted values.</returns>
    public VideoMetadata Prompt(VideoMetadata current, bool guided)
    {
        string? video = null;
        string? title = null;
        string? description = null;
        IReadOnlyList<string>? tags = null;
        string? thumbnail = null;
        List<CaptionMetadata>? captions = null;
        PublishMetadata? publish = null;

        if (guided)
        {
            Console.MarkupLine("[grey]Answer the prompts below. Optional ones accept an empty answer.[/]");
        }

        if (string.IsNullOrWhiteSpace(current.Video))
        {
            video = AskPath("Video file:", InputFileRules.VideoExtensions, optional: false);
        }

        if (string.IsNullOrWhiteSpace(current.Title))
        {
            title = Console.Prompt(new TextPrompt<string>("Title:") { Validator = ValidateTitle });
        }

        if (guided)
        {
            if (current.Description is null && current.DescriptionFile is null
                && Console.Prompt(new ConfirmationPrompt("Write a description in your editor?") { DefaultValue = true }))
            {
                description = environment.DescriptionEditor.Edit(string.Empty);
                if (description is null)
                {
                    Console.MarkupLine("[yellow]The editor didn't finish; continuing without a description.[/]");
                }
            }

            if (current.Tags is null)
            {
                var answer = Console.Prompt(new TextPrompt<string>("Tags (comma-separated, optional):") { AllowEmpty = true });
                tags = UploadOptionParser.SplitTags([answer]);
                if (tags.Count == 0)
                {
                    tags = null;
                }
            }

            if (current.Thumbnail is null)
            {
                thumbnail = AskPath("Thumbnail (.jpg or .png, optional):", InputFileRules.ThumbnailExtensions, optional: true);
            }

            if (current.Captions is null)
            {
                captions = AskCaptions();
            }

            if (current.Publish is null)
            {
                publish = AskPublish();
            }
        }

        return new VideoMetadata
        {
            Video = video,
            Title = title,
            Description = description,
            Tags = tags,
            Thumbnail = thumbnail,
            Captions = captions is { Count: > 0 } ? captions : null,
            Publish = publish,
        };
    }

    private string? AskPath(string prompt, IReadOnlySet<string> extensions, bool optional)
    {
        var answer = Console.Prompt(new TextPrompt<string>(prompt)
        {
            AllowEmpty = optional,
            Validator = value =>
            {
                var trimmed = TrimQuotes(value);
                if (trimmed.Length == 0)
                {
                    return optional ? ValidationResult.Success() : ValidationResult.Error("[red]A file is required.[/]");
                }

                var full = environment.ResolvePath(trimmed);
                if (!File.Exists(full))
                {
                    return ValidationResult.Error($"[red]{Markup.Escape(full)} doesn't exist.[/]");
                }

                return extensions.Contains(Path.GetExtension(full))
                    ? ValidationResult.Success()
                    : ValidationResult.Error($"[red]Use one of: {Markup.Escape(string.Join(", ", extensions.Order(StringComparer.Ordinal)))}.[/]");
            },
        });

        var path = TrimQuotes(answer);
        return path.Length == 0 ? null : environment.ResolvePath(path);
    }

    private List<CaptionMetadata> AskCaptions()
    {
        var captions = new List<CaptionMetadata>();
        while (true)
        {
            var answer = Console.Prompt(new TextPrompt<string>("Caption as [blue]lang=file[/], for example ko=ko.srt (optional, empty to finish):")
            {
                AllowEmpty = true,
                Validator = value =>
                {
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        return ValidationResult.Success();
                    }

                    if (!UploadOptionParser.TryParseCaption(value, environment.CurrentDirectory, out var caption, out var error))
                    {
                        return ValidationResult.Error($"[red]{Markup.Escape(error)}[/]");
                    }

                    return File.Exists(caption.File) ? ValidationResult.Success() : ValidationResult.Error($"[red]{Markup.Escape(caption.File)} doesn't exist.[/]");
                },
            });

            if (string.IsNullOrWhiteSpace(answer))
            {
                return captions;
            }

            UploadOptionParser.TryParseCaption(answer, environment.CurrentDirectory, out var parsed, out _);
            captions.Add(parsed!);
        }
    }

    private PublishMetadata AskPublish()
    {
        var choice = Console.Prompt(new SelectionPrompt<string>()
            .Title("Visibility after the upload (it's uploaded as private first):")
            .AddChoices(PrivateChoice, UnlistedChoice, PublicChoice, ScheduledChoice));

        return choice switch
        {
            UnlistedChoice => new PublishMetadata { Privacy = PrivacyStatus.Unlisted },
            PublicChoice => new PublishMetadata { Privacy = PrivacyStatus.Public },
            ScheduledChoice => new PublishMetadata { Privacy = PrivacyStatus.Public, At = AskSchedule() },
            _ => new PublishMetadata { Privacy = PrivacyStatus.Private },
        };
    }

    private DateTimeOffset AskSchedule()
    {
        var offset = TimeZoneInfo.Local.GetUtcOffset(environment.TimeProvider.GetUtcNow());
        var answer = Console.Prompt(new TextPrompt<string>($"Publish at (local time is UTC{(offset < TimeSpan.Zero ? "-" : "+")}{offset:hh\\:mm}), for example 2026-12-01 09:00:")
        {
            Validator = value => UploadOptionParser.TryParseDateTime(value, out var at) && at > environment.TimeProvider.GetUtcNow()
                ? ValidationResult.Success()
                : ValidationResult.Error("[red]Enter a future date and time, such as 2026-12-01 09:00 or 2026-12-01T09:00:00+09:00.[/]"),
        });

        UploadOptionParser.TryParseDateTime(answer, out var publishAt);
        Console.MarkupLine($"[grey]Scheduled for {publishAt.ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture)}.[/]");
        return publishAt;
    }

    private static ValidationResult ValidateTitle(string value)
    {
        var title = value.Trim();
        if (title.Length == 0)
        {
            return ValidationResult.Error("[red]A title is required.[/]");
        }

        if (title.EnumerateRunes().Count() > MetadataLimits.TitleMaxCharacters)
        {
            return ValidationResult.Error($"[red]Use at most {MetadataLimits.TitleMaxCharacters} characters.[/]");
        }

        return title.AsSpan().IndexOfAny('<', '>') >= 0 ? ValidationResult.Error("[red]The title can't contain < or >.[/]") : ValidationResult.Success();
    }

    /// <summary>Terminals wrap dragged-and-dropped paths in quotes.</summary>
    private static string TrimQuotes(string value) => value.Trim().Trim('"', '\'').Trim();
}

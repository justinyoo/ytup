using System.Globalization;
using System.Text;
using Spectre.Console;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Upload;
using YouTubeUpload.Cli.Commands;

namespace YouTubeUpload.Cli.Rendering;

/// <summary>The final summary shown before confirmation: every value that will be sent, every step, its cost, and its permission.</summary>
internal static class SummaryRenderer
{
    private const string NotSet = "[grey](not set)[/]";

    public static void Render(IAnsiConsole console, UploadPlan plan, AuthStatus? auth, string profile = ProfileName.Default)
    {
        var request = plan.Request;
        var table = new Table()
            .Border(TableBorder.Rounded)
            .Title("[bold]Upload summary[/]")
            .AddColumn("Field")
            .AddColumn("Value");

        table.AddRow("Profile", $"[bold]{Escape(profile)}[/]");
        if (auth is { SignedIn: true })
        {
            if (auth.Identity?.FormatChannel() is { } channel)
            {
                table.AddRow("Channel", Escape(channel));
            }

            if (!string.IsNullOrWhiteSpace(auth.Identity?.AccountEmail))
            {
                table.AddRow("Account", Escape(auth.Identity.AccountEmail));
            }
        }

        table.AddRow("Video", $"{Escape(request.Video.DisplayPath)} ({InputFileGuard.FormatBytes(request.Video.Length)})");
        table.AddRow("Title", Escape(request.Title));
        table.AddRow("Description", DescribeDescription(request.Description));
        table.AddRow("Tags", request.Tags.Count == 0
            ? NotSet
            : $"{Escape(string.Join(", ", request.Tags))} [grey]({MetadataValidator.CombinedTagLength(request.Tags)}/{MetadataLimits.TagsMaxCombinedCharacters})[/]");
        table.AddRow("Category", request.CategoryId is null ? "[grey](YouTube default)[/]" : Escape(VideoCategories.Describe(request.CategoryId)));
        table.AddRow("Language", request.Language is null ? NotSet : Escape(request.Language));
        if (request.Localizations.Count > 0)
        {
            table.AddRow("Localizations", string.Join("\n", request.Localizations.Select(DescribeLocalization)));
        }

        table.AddRow("Thumbnail", request.Thumbnail is null
            ? NotSet
            : $"{Escape(request.Thumbnail.DisplayPath)} ({InputFileGuard.FormatBytes(request.Thumbnail.Length)}) [grey]needs a verified channel[/]");
        table.AddRow("Captions", request.Captions.Count == 0
            ? NotSet
            : string.Join("\n", request.Captions.Select(caption =>
                $"{Escape(caption.Language)}{(caption.Name is null ? string.Empty : $" ({Escape(caption.Name)})")}: {Escape(caption.File.DisplayPath)}")));
        table.AddRow("Playlist", request.PlaylistId is null ? NotSet : Escape(request.PlaylistId));
        table.AddRow("Made for kids", DescribeFlag(request.SelfDeclaredMadeForKids, "[grey](not set: channel default)[/]"));
        table.AddRow("Altered or synthetic content", DescribeFlag(request.ContainsSyntheticMedia, NotSet));
        if (request.Embeddable is not null)
        {
            table.AddRow("Embeddable", DescribeFlag(request.Embeddable, NotSet));
        }

        if (request.PublicStatsViewable is not null)
        {
            table.AddRow("Public stats", DescribeFlag(request.PublicStatsViewable, NotSet));
        }

        if (request.License is { } license)
        {
            table.AddRow("License", license.ToApiValue());
        }

        table.AddRow("Visibility", $"[bold]{Escape(UploadPlanner.DescribeVisibility(request.Privacy, request.PublishAt, asAction: false))}[/] [grey](uploaded as private first)[/]");
        console.Write(table);

        if (plan.ExistingVideoId is { } videoId)
        {
            console.MarkupLine($"[yellow]Resuming:[/] the video was already uploaded as [bold]{Escape(videoId)}[/]. Only the remaining steps run.");
        }
        else if (plan.ExistingState?.UploadSessionUri is not null)
        {
            console.MarkupLine("[yellow]Resuming:[/] an interrupted upload of this file continues where it stopped.");
        }

        var steps = new Table()
            .Border(TableBorder.Simple)
            .AddColumn(new TableColumn("#").NoWrap())
            .AddColumn("Step")
            .AddColumn(new TableColumn("API").NoWrap())
            .AddColumn(new TableColumn("Quota").RightAligned().NoWrap())
            .AddColumn(new TableColumn("Permission").NoWrap());

        for (var i = 0; i < plan.Steps.Count; i++)
        {
            var step = plan.Steps[i];
            steps.AddRow(
                (i + 1).ToString(CultureInfo.InvariantCulture),
                Escape(step.Title),
                Escape(step.ApiCalls),
                step.Kind == UploadStepKind.Upload ? "1 upload" : step.QuotaUnits.ToString(CultureInfo.InvariantCulture),
                Escape(YouTubeScopes.ShortName(step.Scope)));
        }

        console.Write(steps);

        var quota = new StringBuilder($"Estimated quota: {plan.QuotaUnits.ToString(CultureInfo.InvariantCulture)} of 10,000 daily units");
        if (plan.VideoInsertCalls > 0)
        {
            quota.Append(", plus 1 of the 100 daily videos.insert calls");
        }

        console.MarkupLine($"[grey]{Escape(quota.Append('.').ToString())}[/]");
        console.MarkupLine(DescribeAuthorization(plan, auth));
    }

    private static string DescribeAuthorization(UploadPlan plan, AuthStatus? auth)
    {
        var needed = AuthCommands.FormatScopes(plan.RequiredScopes);
        var forceSslSteps = plan.ForceSslSteps.Select(step => step.Kind switch
        {
            UploadStepKind.Caption => "captions",
            UploadStepKind.Playlist => "playlist",
            UploadStepKind.Publish => "publishing",
            _ => step.Kind.ToString().ToLowerInvariant(),
        }).Distinct().ToList();

        var why = forceSslSteps.Count == 0 ? string.Empty : $" (youtube.force-ssl is needed for {string.Join(", ", forceSslSteps)})";
        if (auth is null || !auth.SignedIn)
        {
            return $"Permissions: {Escape(needed)}{Escape(why)}. [yellow]You'll sign in with Google in your browser.[/]";
        }

        var missing = plan.RequiredScopes.Where(scope => !YouTubeScopes.Satisfies(auth.GrantedScopes, scope)).ToList();
        return missing.Count == 0
            ? $"Permissions: {Escape(needed)}{Escape(why)}. [green]Already granted.[/]"
            : $"Permissions: {Escape(needed)}{Escape(why)}. [yellow]Your sign-in lacks {Escape(AuthCommands.FormatScopes(missing))}; your browser will ask you to grant it.[/]";
    }

    private static string DescribeDescription(string? description)
    {
        if (description is null)
        {
            return NotSet;
        }

        var lines = description.Split('\n');
        var firstLine = lines[0].Length > 60 ? lines[0][..60] + "…" : lines[0];
        var characters = description.EnumerateRunes().Count();
        return $"{Escape(firstLine)} [grey]({lines.Length} line{(lines.Length == 1 ? string.Empty : "s")}, {characters.ToString("N0", CultureInfo.InvariantCulture)}/{MetadataLimits.DescriptionMaxCharacters.ToString("N0", CultureInfo.InvariantCulture)} characters)[/]";
    }

    private static string DescribeLocalization(LocalizedMetadata localization)
    {
        var lines = localization.Description.Split('\n');
        var characters = localization.Description.EnumerateRunes().Count();
        return $"{Escape(localization.Language)}: {Escape(localization.Title)} [grey]({lines.Length} line{(lines.Length == 1 ? string.Empty : "s")}, {characters.ToString("N0", CultureInfo.InvariantCulture)}/{MetadataLimits.DescriptionMaxCharacters.ToString("N0", CultureInfo.InvariantCulture)} characters)[/]";
    }

    private static string DescribeFlag(bool? value, string unset) => value switch
    {
        true => "yes",
        false => "no",
        null => unset,
    };

    private static string Escape(string value) => Markup.Escape(value);
}

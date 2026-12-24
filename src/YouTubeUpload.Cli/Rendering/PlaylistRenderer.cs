using System.Globalization;
using Spectre.Console;
using YouTubeUpload.Cli.Commands;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Playlists;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Update;

namespace YouTubeUpload.Cli.Rendering;

/// <summary>Renders playlist listings, details, items, and dry-run/confirmation summaries.</summary>
internal static class PlaylistRenderer
{
    private const string NotSet = "[grey](not set)[/]";

    public static void RenderList(
        IAnsiConsole console,
        IReadOnlyList<PlaylistDetails> playlists,
        AuthStatus? auth,
        string profile,
        int readQuotaUnits,
        string? privacyFilter)
    {
        var channel = auth?.Identity?.FormatChannel();
        var title = channel is null
            ? $"Playlists for profile '{Escape(profile)}'"
            : $"Playlists for '{Escape(profile)}' ({Escape(channel)})";
        if (!string.IsNullOrWhiteSpace(privacyFilter))
        {
            title += $" — privacy: {Escape(privacyFilter)}";
        }

        if (playlists.Count == 0)
        {
            console.MarkupLine(string.IsNullOrWhiteSpace(privacyFilter)
                ? $"No playlists found for profile '[bold]{Escape(profile)}[/]'."
                : $"No {Escape(privacyFilter)} playlists found for profile '[bold]{Escape(profile)}[/]'.");
            console.MarkupLine($"[grey]Quota used: {readQuotaUnits.ToString(CultureInfo.InvariantCulture)} read unit{(readQuotaUnits == 1 ? string.Empty : "s")} of 10,000 daily units.[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .Title($"[bold]{title}[/]")
            .AddColumn("Title")
            .AddColumn(new TableColumn("Playlist ID").NoWrap())
            .AddColumn(new TableColumn("Privacy").NoWrap())
            .AddColumn(new TableColumn("Videos").RightAligned().NoWrap())
            .AddColumn(new TableColumn("Language").NoWrap())
            .AddColumn(new TableColumn("Created").NoWrap());

        foreach (var playlist in playlists)
        {
            table.AddRow(
                Escape(playlist.Title),
                Escape(playlist.PlaylistId),
                Escape(playlist.PrivacyStatus),
                playlist.ItemCount.ToString("N0", CultureInfo.InvariantCulture),
                string.IsNullOrWhiteSpace(playlist.DefaultLanguage) ? NotSet : Escape(playlist.DefaultLanguage),
                playlist.PublishedAt is { } published
                    ? published.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : NotSet);
        }

        console.Write(table);
        console.MarkupLine(
            $"[grey]Showing {playlists.Count.ToString("N0", CultureInfo.InvariantCulture)} playlist{(playlists.Count == 1 ? string.Empty : "s")}. " +
            $"Quota used: {readQuotaUnits.ToString(CultureInfo.InvariantCulture)} read unit{(readQuotaUnits == 1 ? string.Empty : "s")} of 10,000 daily units.[/]");
    }

    public static void RenderShow(
        IAnsiConsole console,
        PlaylistDetails playlist,
        IReadOnlyList<PlaylistItemDetails>? items,
        AuthStatus? auth,
        string profile,
        int readQuotaUnits)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .Title("[bold]Playlist details[/]")
            .AddColumn("Field")
            .AddColumn("Value");

        table.AddRow("Profile", $"[bold]{Escape(profile)}[/]");
        if (auth is { SignedIn: true } && auth.Identity?.FormatChannel() is { } signedInChannel)
        {
            table.AddRow("Signed-in channel", Escape(signedInChannel));
        }

        table.AddRow("Title", Escape(playlist.Title));
        table.AddRow("Playlist ID", Escape(playlist.PlaylistId));
        table.AddRow("URL", Escape(playlist.Url));
        if (!string.IsNullOrWhiteSpace(playlist.ChannelTitle))
        {
            table.AddRow("Channel", Escape(playlist.ChannelTitle));
        }

        table.AddRow("Privacy", Escape(playlist.PrivacyStatus));
        table.AddRow("Videos", playlist.ItemCount.ToString("N0", CultureInfo.InvariantCulture));
        table.AddRow("Default language", string.IsNullOrWhiteSpace(playlist.DefaultLanguage) ? NotSet : Escape(playlist.DefaultLanguage));
        table.AddRow("Created", playlist.PublishedAt is { } created
            ? Escape(created.ToLocalTime().ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture))
            : NotSet);
        table.AddRow("Description", string.IsNullOrWhiteSpace(playlist.Description) ? NotSet : Escape(playlist.Description));

        var nonDefaultLocalizations = playlist.Localizations.Values
            .Where(entry => string.IsNullOrWhiteSpace(playlist.DefaultLanguage)
                || !string.Equals(entry.Language, playlist.DefaultLanguage, StringComparison.OrdinalIgnoreCase))
            .OrderBy(entry => entry.Language, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (nonDefaultLocalizations.Count > 0)
        {
            var summary = string.Join('\n', nonDefaultLocalizations.Select(entry =>
                string.IsNullOrEmpty(entry.Description)
                    ? $"{entry.Language}: {entry.Title}"
                    : $"{entry.Language}: {entry.Title} ({entry.Description.EnumerateRunes().Count().ToString("N0", CultureInfo.InvariantCulture)} desc chars)"));
            table.AddRow("Localizations", Escape(summary));
        }

        console.Write(table);

        if (items is not null)
        {
            if (items.Count == 0)
            {
                console.MarkupLine("[grey]This playlist has no videos.[/]");
            }
            else
            {
                var itemsTable = new Table()
                    .Border(TableBorder.Rounded)
                    .Title("[bold]Videos[/]")
                    .AddColumn(new TableColumn("#").RightAligned().NoWrap())
                    .AddColumn("Title")
                    .AddColumn(new TableColumn("Video ID").NoWrap())
                    .AddColumn(new TableColumn("Privacy").NoWrap())
                    .AddColumn(new TableColumn("Item ID").NoWrap());

                foreach (var item in items)
                {
                    itemsTable.AddRow(
                        item.Position.ToString(CultureInfo.InvariantCulture),
                        string.IsNullOrWhiteSpace(item.Title) ? NotSet : Escape(item.Title),
                        Escape(item.VideoId),
                        string.IsNullOrWhiteSpace(item.PrivacyStatus) ? NotSet : Escape(item.PrivacyStatus),
                        Escape(item.ItemId));
                }

                console.Write(itemsTable);
            }
        }

        console.MarkupLine($"[grey]Quota used: {readQuotaUnits.ToString(CultureInfo.InvariantCulture)} read unit{(readQuotaUnits == 1 ? string.Empty : "s")} of 10,000 daily units.[/]");
    }

    public static void RenderCreateSummary(IAnsiConsole console, PlaylistCreatePlan plan, AuthStatus? auth, string profile = ProfileName.Default)
    {
        var request = plan.Request;
        var table = new Table()
            .Border(TableBorder.Rounded)
            .Title("[bold]Create playlist summary[/]")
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

        table.AddRow("Title", Escape(request.Title));
        table.AddRow("Description", FormatDescription(request.Description));
        table.AddRow("Privacy", Escape(request.PrivacyStatus));
        table.AddRow("Default language", string.IsNullOrWhiteSpace(request.DefaultLanguage) ? NotSet : Escape(request.DefaultLanguage));
        if (request.Localizations is { Count: > 0 } localizations)
        {
            var summary = string.Join(", ", localizations.Select(item => $"{item.Language} ({Truncate(item.Title, 32)})"));
            table.AddRow("Localizations", Escape(summary));
        }

        console.Write(table);
        RenderStepsTable(console, plan.Steps);
        console.MarkupLine($"[grey]Estimated quota: {plan.QuotaUnits.ToString(CultureInfo.InvariantCulture)} of 10,000 daily units.[/]");
        console.MarkupLine(DescribeAuthorization(plan.RequiredScopes, auth));
    }

    public static void RenderMutationSummary(
        IAnsiConsole console,
        string title,
        PlaylistDetails current,
        IReadOnlyList<UpdateFieldChange> changes,
        IReadOnlyList<string> notes,
        IReadOnlyList<UpdateReadCall> readCalls,
        IReadOnlyList<PlaylistStep> steps,
        int readQuotaUnits,
        int writeQuotaUnits,
        int totalQuotaUnits,
        IReadOnlySet<string> writeRequiredScopes,
        AuthStatus? auth,
        string profile = ProfileName.Default)
    {
        var header = new Table()
            .Border(TableBorder.Rounded)
            .Title($"[bold]{Escape(title)}[/]")
            .AddColumn("Field")
            .AddColumn("Value");

        header.AddRow("Profile", $"[bold]{Escape(profile)}[/]");
        if (auth is { SignedIn: true })
        {
            if (auth.Identity?.FormatChannel() is { } channel)
            {
                header.AddRow("Channel", Escape(channel));
            }

            if (!string.IsNullOrWhiteSpace(auth.Identity?.AccountEmail))
            {
                header.AddRow("Account", Escape(auth.Identity.AccountEmail));
            }
        }

        header.AddRow("Playlist", $"{Escape(current.Title)} [grey]({Escape(current.Url)})[/]");
        if (!string.IsNullOrWhiteSpace(current.ChannelTitle))
        {
            header.AddRow("Playlist channel", Escape(current.ChannelTitle));
        }

        console.Write(header);

        if (changes.Count > 0)
        {
            var diff = new Table()
                .Border(TableBorder.Rounded)
                .Title("[bold]Changes[/]")
                .AddColumn("Field")
                .AddColumn("Current")
                .AddColumn("New");

            foreach (var change in changes)
            {
                diff.AddRow(Escape(change.Field), $"[grey]{Escape(change.Current)}[/]", Escape(change.New));
            }

            console.Write(diff);
        }

        foreach (var note in notes)
        {
            console.MarkupLine($"[grey]Note: {Escape(note)}[/]");
        }

        RenderStepsTable(console, steps);

        var readSummary = string.Join(", ", readCalls.GroupBy(c => c.ApiCall)
            .Select(g => g.Count() == 1 ? $"{g.Key} ({g.Sum(x => x.QuotaUnits)})" : $"{g.Key} x{g.Count()} ({g.Sum(x => x.QuotaUnits)})"));
        console.MarkupLine(
            $"[grey]Estimated quota: {writeQuotaUnits.ToString(CultureInfo.InvariantCulture)} write unit{(writeQuotaUnits == 1 ? string.Empty : "s")} " +
            $"+ {readQuotaUnits.ToString(CultureInfo.InvariantCulture)} read ({Escape(readSummary)}) = " +
            $"{totalQuotaUnits.ToString(CultureInfo.InvariantCulture)} of 10,000 daily units.[/]");

        console.MarkupLine(DescribeAuthorization(writeRequiredScopes, auth));
    }

    private static void RenderStepsTable(IAnsiConsole console, IReadOnlyList<PlaylistStep> steps)
    {
        var table = new Table()
            .Border(TableBorder.Simple)
            .AddColumn(new TableColumn("#").NoWrap())
            .AddColumn("Step")
            .AddColumn(new TableColumn("API").NoWrap())
            .AddColumn(new TableColumn("Quota").RightAligned().NoWrap())
            .AddColumn(new TableColumn("Permission").NoWrap());

        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            table.AddRow(
                (i + 1).ToString(CultureInfo.InvariantCulture),
                Escape(step.Title),
                Escape(step.ApiCalls),
                step.QuotaUnits.ToString(CultureInfo.InvariantCulture),
                Escape(YouTubeScopes.ShortName(step.Scope)));
        }

        console.Write(table);
    }

    private static string DescribeAuthorization(IReadOnlySet<string> requiredScopes, AuthStatus? auth)
    {
        var needed = AuthCommands.FormatScopes(requiredScopes);
        if (auth is null || !auth.SignedIn)
        {
            return $"Permissions: {Escape(needed)}. [yellow]You'll sign in with Google in your browser.[/]";
        }

        var missing = requiredScopes.Where(scope => !YouTubeScopes.Satisfies(auth.GrantedScopes, scope)).ToList();
        return missing.Count == 0
            ? $"Permissions: {Escape(needed)}. [green]Already granted.[/]"
            : $"Permissions: {Escape(needed)}. [yellow]Your sign-in lacks {Escape(AuthCommands.FormatScopes(missing))}; your browser will ask you to grant it when applying.[/]";
    }

    private static string FormatDescription(string? description)
    {
        if (string.IsNullOrEmpty(description))
        {
            return NotSet;
        }

        var chars = description.EnumerateRunes().Count();
        var lines = description.Split('\n').Length;
        return Escape($"{chars.ToString("N0", CultureInfo.InvariantCulture)} chars, {lines.ToString("N0", CultureInfo.InvariantCulture)} line{(lines == 1 ? string.Empty : "s")}");
    }

    private static string Truncate(string value, int maxChars)
    {
        var runes = value.EnumerateRunes().ToList();
        return runes.Count <= maxChars ? value : string.Concat(runes.Take(maxChars - 1)) + "…";
    }

    private static string Escape(string value) => Markup.Escape(value);
}

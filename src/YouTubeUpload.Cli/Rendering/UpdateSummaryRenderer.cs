using System.Globalization;
using Spectre.Console;
using YouTubeUpload.Cli.Commands;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Update;

namespace YouTubeUpload.Cli.Rendering;

/// <summary>Shows the before/after diff, planned API calls, quota cost, and permissions before an update runs.</summary>
internal static class UpdateSummaryRenderer
{
    public static void Render(IAnsiConsole console, UpdatePlan plan, AuthStatus? auth, string profile = ProfileName.Default)
    {
        var current = plan.Current;
        var header = new Table()
            .Border(TableBorder.Rounded)
            .Title("[bold]Update summary[/]")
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

        header.AddRow("Video", $"{Escape(current.Snippet.Title)} [grey](https://youtu.be/{Escape(current.VideoId)})[/]");
        if (!string.IsNullOrWhiteSpace(current.ChannelTitle))
        {
            header.AddRow("Video channel", Escape(current.ChannelTitle));
        }

        console.Write(header);

        if (plan.Changes.Count > 0)
        {
            var diff = new Table()
                .Border(TableBorder.Rounded)
                .Title("[bold]Changes[/]")
                .AddColumn("Field")
                .AddColumn("Current")
                .AddColumn("New");

            foreach (var change in plan.Changes)
            {
                diff.AddRow(Escape(change.Field), $"[grey]{Escape(change.Current)}[/]", Escape(change.New));
            }

            console.Write(diff);
        }

        foreach (var note in plan.Notes)
        {
            console.MarkupLine($"[grey]Note: {Escape(note)}[/]");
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
                step.QuotaUnits.ToString(CultureInfo.InvariantCulture),
                Escape(YouTubeScopes.ShortName(step.Scope)));
        }

        console.Write(steps);

        var readSummary = string.Join(", ", plan.ReadCalls.GroupBy(c => c.ApiCall)
            .Select(g => g.Count() == 1 ? $"{g.Key} ({g.Sum(x => x.QuotaUnits)})" : $"{g.Key} x{g.Count()} ({g.Sum(x => x.QuotaUnits)})"));
        console.MarkupLine(
            $"[grey]Estimated quota: {plan.WriteQuotaUnits.ToString(CultureInfo.InvariantCulture)} write unit{(plan.WriteQuotaUnits == 1 ? string.Empty : "s")} " +
            $"+ {plan.ReadQuotaUnits.ToString(CultureInfo.InvariantCulture)} read ({Escape(readSummary)}) = " +
            $"{plan.TotalQuotaUnits.ToString(CultureInfo.InvariantCulture)} of 10,000 daily units.[/]");

        console.MarkupLine(DescribeAuthorization(plan, auth));
    }

    private static string DescribeAuthorization(UpdatePlan plan, AuthStatus? auth)
    {
        var needed = AuthCommands.FormatScopes(plan.WriteRequiredScopes);
        if (auth is null || !auth.SignedIn)
        {
            return $"Permissions: {Escape(needed)}. [yellow]You'll sign in with Google in your browser.[/]";
        }

        var missing = plan.WriteRequiredScopes.Where(scope => !YouTubeScopes.Satisfies(auth.GrantedScopes, scope)).ToList();
        return missing.Count == 0
            ? $"Permissions: {Escape(needed)}. [green]Already granted.[/]"
            : $"Permissions: {Escape(needed)}. [yellow]Your sign-in lacks {Escape(AuthCommands.FormatScopes(missing))}; your browser will ask you to grant it when applying.[/]";
    }

    private static string Escape(string value) => Markup.Escape(value);
}

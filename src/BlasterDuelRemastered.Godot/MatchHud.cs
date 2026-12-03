using System.Text;
using System.Collections.Generic;
using BlasterDuelRemastered.Core;
using Godot;

internal sealed class MatchHud(PanelContainer panel, Control results)
{
    private readonly RichTextLabel _text = panel.GetNode<RichTextLabel>("Text");
    private readonly RichTextLabel _resultsText = results.GetNode<RichTextLabel>("Center/Card/Text");
    private static readonly string[] Colours = ["#ff7373", "#80ef98", "#f5e978", "#88baff", "#f18cf7", "#ffba72"];

    internal void Present(MatchSnapshot match, ScoringRules rules, Rect2 fit, bool classic)
    {
        if (match.Outcome is { } outcome)
        {
            panel.Hide();
            if (!results.Visible)
            {
                var heading = outcome.LeagueEnded ? "League results" : $"Round {match.RoundNumber} results";
                var summary = outcome switch
                {
                    { Champion: int champion } => $"P{champion + 1} wins the league",
                    { LeagueEnded: true } => "No pilot reached the league target",
                    _ => $"P{outcome.FlyoutWinner + 1} wins the round"
                };
                var action = outcome.LeagueEnded ? "New league" : "Next round";
                var table = new StringBuilder($"[center][font_size=28][b]{heading}[/b][/font_size]\n{summary}\n");
                if (outcome.LeagueEnded)
                    table.AppendLine($"Round {match.RoundNumber} flyout winner: P{outcome.FlyoutWinner + 1}");
                table.AppendLine($"League target: {rules.LeagueTarget}\n");
                AppendStandings(table, outcome.Standings);
                table.Append($"\n\n[b]{action}[/b]  |  N / Enter / A[/center]");
                _resultsText.Text = table.ToString();
                results.Show();
            }
            return;
        }

        results.Hide();
        var liveHeading = match.Phase == RoundPhase.Flyout
            ? $"P{match.FlyoutWinner + 1} wins the round"
            : $"Round {match.RoundNumber}  |  Target {rules.RoundTarget}";
        var text = new StringBuilder($"[b]{liveHeading}[/b]\nLeague target: {rules.LeagueTarget}\n");
        AppendStandings(text, match.Pilots);
        var content = text.ToString();
        if (_text.Text != content)
            _text.Text = content;

        panel.Show();
        panel.ResetSize();
        var margin = !classic && fit.Position.X >= panel.Size.X + 18;
        panel.Position = new Vector2(margin ? fit.Position.X - panel.Size.X - 9 : fit.End.X - panel.Size.X - 9,
            fit.Position.Y + 9);
    }

    private static void AppendStandings(StringBuilder text, IReadOnlyList<PilotStanding> pilots)
    {
        text.Append("[table=3][cell][b]Pilot[/b][/cell][cell][b]Score[/b][/cell][cell][b]League[/b][/cell]");
        foreach (var pilot in pilots)
        {
            text.Append($"[cell][color={Colours[pilot.Slot]}]P{pilot.Slot + 1}[/color] {(pilot.IsHuman ? "Human" : "AI")}[/cell]");
            text.Append($"[cell]{pilot.RoundScore}[/cell][cell]{pilot.LeaguePoints}{(pilot.Awarded ? " (+1)" : "")}[/cell]");
        }
        text.Append("[/table]");
    }
}

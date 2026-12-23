using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using Yaar.Application;
using Yaar.Manager.Core;
using Yaar.Manager.Views;

namespace Yaar.Screenshots;

/// <summary>Opens every page of the manager with the demo data and looks at what is on the screen: a text that is or starts with the id of a
/// rule or the number of a pull request has to be a link (change add-reference-links, D7 stage 2). The pages come from
/// <see cref="NavigationMap"/>, so a new page is checked without a change here. <c>views:Reference.Plain</c> marks what is text on purpose.</summary>
internal static partial class LinkCheck
{
    public static async Task RunAsync(MainViewModel vm, FrameworkElement host, string rules)
    {
        var ids = ProjectService.Overview(rules, activeOnly: false).Rows.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        var problems = new List<string>();
        var links = new Dictionary<string, (int Rules, int PullRequests)>(StringComparer.Ordinal);

        async Task Page(string name)
        {
            // What a page starts itself, such as a report that fetches as a job, ends before it is looked at.
            for (var i = 0; i < 2; i++)
            {
                if (vm.Page is BusyViewModel busy)
                {
                    await busy.Loading;
                }

                await SettleAsync();
                await vm.References.Reading;
            }

            await SettleAsync();
            var found = new Found();
            Look(host, ids, found);
            links[name] = (found.Rules, found.PullRequests);
            problems.AddRange(found.Plain.Distinct(StringComparer.Ordinal).Select(t => $"{name}: \"{t}\" is not a link"));
            Console.WriteLine($"{name}: {found.Rules} rule links, {found.PullRequests} pull request links, {found.Plain.Count} plain ids");
        }

        // Data first: a measurement, a review, the report of the period.
        vm.Measure(["DEMO-001"]);
        await vm.Measuring;
        await Page("Gym, a measurement");
        vm.OpenRunReview(null, start: true);
        await vm.Reviewing;
        await Page("Run review");
        vm.Navigate(NavigationMap.QualityReport);
        var quality = (QualityReportViewModel)vm.Page;
        await quality.Loading;
        await quality.ReviewNewCommand.ExecuteAsync(null);

        foreach (var entry in NavigationMap.Entries)
        {
            vm.Navigate(entry.Key);
            await Page(entry.Label);
            if (vm.Page is LastRunPageViewModel last)
            {
                var table = last.SelectedTab!.Table;
                last.SelectCell(new GridCell(0, table.RuleIds!.TakeWhile(r => r is null).Count()));
                await Page(entry.Label + ", a cell");
                last.AllCommand.Execute(null);
                await Page(entry.Label + ", full matrix");
            }
            else if (vm.Page is EffectivenessViewModel effectiveness)
            {
                effectiveness.Selected = effectiveness.Rows.FirstOrDefault();
                await Page(entry.Label + ", a rule");
            }
        }

        vm.OpenToDo();
        await ((ToDoPageViewModel)vm.Page).Loading;
        ((ToDoPageViewModel)vm.Page).GoThroughCommand.Execute(null);
        await Page("Findings");
        ((FindingQueueViewModel)vm.Page).ShowRulesCommand.Execute(null);
        await Page("Findings, rules in this review");
        vm.OpenRule("DEMO-001");
        await Page("Rule");
        vm.SearchOpen = true;
        vm.Search.Query = "demo";
        await Page("Search");
        vm.SearchOpen = false;

        // A page without data would pass whatever it shows.
        foreach (var (page, rule, pullRequest) in new[]
        {
            ("Last run", true, true), ("Open pull requests", false, true), ("To do", false, true), ("Rules", true, false), ("Costs", true, false), ("Performance", true, false),
            ("Quality report", true, false), ("Rule effectiveness", true, false), ("Findings", true, false), ("Findings, rules in this review", true, false), ("Run review", false, true),
        })
        {
            if ((rule && links[page].Rules == 0) || (pullRequest && links[page].PullRequests == 0))
            {
                problems.Add($"{page}: shows no link to a {(rule && links[page].Rules == 0 ? "rule" : "pull request")}; the check needs demo data there");
            }
        }

        if (problems.Count > 0)
        {
            // The first line is an annotation of the run, so the reason is on the page of the pull request.
            foreach (var problem in problems)
            {
                Console.WriteLine("::error title=Links on every page::" + problem);
            }

            throw new InvalidOperationException($"{problems.Count} ids are not links; use RuleLink or PullRequestLink (ui-guideline section 6).");
        }
    }

    /// <summary>Shorter than for a picture: nothing has to be sharp, only there.</summary>
    private static async Task SettleAsync()
    {
        for (var i = 0; i < 3; i++)
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await Task.Delay(40);
        }
    }

    private sealed class Found
    {
        public int Rules { get; set; }

        public int PullRequests { get; set; }

        public List<string> Plain { get; } = [];
    }

    private static void Look(DependencyObject node, HashSet<string> ids, Found found)
    {
        switch (node)
        {
            case UIElement { IsVisible: false }:
                return;
            case RuleLink { Command: not null }:
                found.Rules++;
                return;
            case PullRequestLink { Command: not null }:
                found.PullRequests++;
                return;

            // A choice, typed text, and the free text of messages, comments and code.
            case RuleLink or PullRequestLink or TextBox or ComboBox or CheckBox or MarkdownView or CodeView:
                return;
            case not null when Reference.GetPlain(node) is not null:
                return;
            case TextBlock block:
                var plain = new System.Text.StringBuilder();
                foreach (var inline in block.Inlines)
                {
                    if (inline is Hyperlink { CommandParameter: string })
                    {
                        found.Rules++;
                    }
                    else if (inline is Hyperlink { CommandParameter: int })
                    {
                        found.PullRequests++;
                    }
                    else if (inline is Run run)
                    {
                        plain.Append(run.Text);
                        continue;
                    }

                    plain.Append('\n');
                }

                found.Plain.AddRange(plain.ToString().Split('\n').Select(l => l.Trim()).Where(l => StartsWithId(l, ids)));
                break;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            Look(VisualTreeHelper.GetChild(node, i), ids, found);
        }
    }

    private static bool StartsWithId(string text, HashSet<string> ids) =>
        Number().IsMatch(text) || (Id().Match(text) is { Success: true } match && ids.Contains(match.Value));

    [GeneratedRegex(@"^#\d+\b")]
    private static partial Regex Number();

    [GeneratedRegex(@"^[\w-]+")]
    private static partial Regex Id();
}

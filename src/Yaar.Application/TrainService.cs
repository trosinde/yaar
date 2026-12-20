using System.Globalization;
using Yaar.Core;
using Yaar.Core.Gym;

namespace Yaar.Application;

/// <summary>A rule the manager can measure without a measurement yet, with the most calls it may take.</summary>
public sealed record UntestedRule(string RuleId, string Title, int Calls, bool Again = false);

/// <summary>Everything the rule detail shows of one rule.</summary>
/// <param name="Text">The rule file as it is.</param>
/// <param name="Cases">Test cases of the rule from <c>evaluation/expected-findings.md</c>.</param>
/// <param name="Row">The row of the rule overview: cases, last measurement, next step.</param>
public sealed record RuleDetail(Rule Rule, string Text, IReadOnlyList<TestCase> Cases, RuleRow Row, IReadOnlyList<RuleLevel> Levels);

/// <summary>Training from the manager: untested rules, rule detail, state and push of the rule folder, history of a rule
/// (change add-manager-train, designs D3 and D6). Measuring and releasing stay in <see cref="GymService"/>.</summary>
public sealed class TrainService(YaarEnvironment environment)
{
    private readonly YaarEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

    private RuleRepository Rules => new(_environment.Git);

    /// <summary>Rules whose next step is "measure" and rules measured with an older prompt (decision 80), with cases × gym models × runs as the most calls.</summary>
    public static IReadOnlyList<UntestedRule> Untested(string root, int runs = GymMeasure.DefaultRuns)
    {
        var loaded = RuleLoader.Load(root);
        var expected = ExpectedFindings.Load(root);
        return [.. ProjectService.Overview(root, activeOnly: false).Rows
            .Where(r => r.Action == RuleAction.Measure || r.OldPrompt)
            .Select(r =>
            {
                var rule = loaded.Rules.First(x => x.Id == r.Id);
                var models = GymMeasure.SelectModels(rule, loaded.Config.Gym, null).Count;
                return new UntestedRule(r.Id, r.Title, expected.For(r.Id).Count * models * runs, r.OldPrompt);
            })];
    }

    /// <summary>The question before "Measure untested", the same in the manager and in YAAR Web (change add-web-train-parity).</summary>
    public static string UntestedQuestion(IReadOnlyList<UntestedRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var again = rules.Count(r => r.Again);
        return (again == 0 ? "" : string.Create(CultureInfo.InvariantCulture, $"{again} of these rules {(again == 1 ? "was" : "were")} measured with an older prompt of YAAR.\n\n"))
            + string.Create(CultureInfo.InvariantCulture,
            $"Measure {rules.Count} rules ({string.Join(", ", rules.Select(r => r.RuleId))}) with up to {rules.Sum(r => r.Calls)} model calls?");
    }

    /// <summary>Rule, its text, its cases, its overview row and the levels of <c>yaar.json</c>; throws when the rule is
    /// not found or invalid.</summary>
    public static RuleDetail Detail(string root, string ruleId)
    {
        var loaded = RuleLoader.Load(root);
        var rule = loaded.Rules.FirstOrDefault(r => r.Id == ruleId)
            ?? throw new InvalidOperationException($"rule '{ruleId}' not found or invalid");
        var row = ProjectService.Overview(root, activeOnly: false).Rows.First(r => r.Id == ruleId);
        return new RuleDetail(rule, File.ReadAllText(Path.Join(root, rule.RelativePath)), ExpectedFindings.Load(root).For(ruleId), row,
            loaded.Config.Levels);
    }

    /// <summary>Branch, head, local and server commits of the project's rule folder; fetches first when asked.</summary>
    public RuleFolderState? State(Project project, bool fetch)
    {
        ArgumentNullException.ThrowIfNull(project);
        return Rules.State(project.Rules, project.RulesBranch, fetch);
    }

    /// <summary>Pushes the rule branch as a fast-forward; throws with git's reason otherwise.</summary>
    public string Push(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var rules = Rules;
        var branch = project.RulesBranch ?? rules.CurrentBranch(project.Rules)
            ?? throw new InvalidOperationException($"{project.Rules} is not a git repository on a branch");
        return rules.Push(project.Rules, branch);
    }

    /// <summary>The last commits that changed the rule's file.</summary>
    public IReadOnlyList<RuleCommit> History(string root, Rule rule, int max = 20)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return Rules.History(root, rule.RelativePath, max);
    }
}

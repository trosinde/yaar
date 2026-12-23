using Yaar.Web.Data;

namespace Yaar.Web.Services;

/// <summary>Where a rule id leads on a page (change add-reference-links, D5 and D6): to the rule in Train for who may see Train, else to its
/// wiki page when the project has one. Read once per request, however many ids a page shows.</summary>
public sealed partial class RuleLinks(WorkspaceFactory workspaces, ILogger<RuleLinks> logger)
{
    private readonly WorkspaceFactory _workspaces = workspaces ?? throw new ArgumentNullException(nameof(workspaces));
    private readonly Dictionary<int, IReadOnlyDictionary<string, string?>?> _rules = [];

    /// <summary>The target of a rule id with its tooltip; without a target the id is text.</summary>
    public (string? Href, string ToolTip) Of(WebProject project, Permissions rights, string ruleId)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(rights);
        var rules = Rules(project);
        if (rules is not null && !rules.ContainsKey(ruleId))
        {
            return (null, "Not in the rule folder any more");
        }

        if (rights.CanSeeTrain(project.Id))
        {
            return ("/train/rule?id=" + Uri.EscapeDataString(ruleId), "Open rule " + ruleId);
        }

        // The address comes from yaar.json of the rule repository: only a web address becomes a link.
        return rules?.GetValueOrDefault(ruleId) is { } wiki && Uri.TryCreate(wiki, UriKind.Absolute, out var page) && page.Scheme is "https" or "http"
            ? (page.AbsoluteUri, "Wiki page of " + ruleId)
            : (null, "");
    }

    /// <summary>The rules of the project with their wiki address; null when they are not here or not readable: then every id stays a link.</summary>
    private IReadOnlyDictionary<string, string?>? Rules(WebProject project)
    {
        if (!_rules.TryGetValue(project.Id, out var rules))
        {
            try
            {
                rules = _workspaces.Open(project).RulePages();
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException or UnauthorizedAccessException)
            {
                LogNotReadable(logger, ex, project.Name);
            }

            _rules[project.Id] = rules;
        }

        return rules;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The rules of {Project} are not readable; their ids stay links.")]
    private static partial void LogNotReadable(ILogger logger, Exception ex, string project);
}

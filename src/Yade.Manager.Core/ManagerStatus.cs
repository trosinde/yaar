using System.Globalization;
using Yade.Application;

namespace Yade.Manager.Core;

/// <summary>States of the tray icon, the same as in the owner's MCP managers.</summary>
public enum ManagerState
{
    /// <summary>Ready.</summary>
    Running,

    /// <summary>Findings or rules wait for the user (yellow dot); used from phase 2 on.</summary>
    Attention,

    /// <summary>No model source or no project (red dot).</summary>
    Error,

    /// <summary>Automation paused (grey); used from phase 4 on.</summary>
    Stopped,
}

/// <summary>State and status text of the manager for the tray (design D5).</summary>
public sealed record ManagerStatus(ManagerState State, string Text)
{
    /// <summary>Error when no model source is set up or no project exists, else running.</summary>
    public static ManagerStatus Compute(ModelSource source, int projects) =>
        !source.SettingsExist ? new(ManagerState.Error, "No model source set up")
        : projects == 0 ? new(ManagerState.Error, "No project")
        : new(ManagerState.Running, projects == 1 ? "Ready · 1 project" : string.Create(CultureInfo.InvariantCulture, $"Ready · {projects} projects"));

    /// <summary>"YADE – &lt;status&gt;", at most 63 characters (Windows limit for tray tooltips).</summary>
    public string Tooltip
    {
        get
        {
            var text = "YADE – " + Text;
            return text.Length > 63 ? text[..63] : text;
        }
    }
}

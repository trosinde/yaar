using Yade.Core;

namespace Yade.Manager.Core;

/// <summary>"Improve in OpenCode" and "Add cases" (requirement "Improve and add cases in OpenCode", design D5): opens
/// OpenCode in the project's rule folder and puts the prompt for the skill on the clipboard.</summary>
public static class OpenCodeLauncher
{
    /// <summary>Opens OpenCode for <paramref name="prompt"/>; returns the message for the user. OpenCode is looked for on
    /// the thread pool (installed programs, <c>PATH</c>); clipboard and start run on the caller's thread (design D4 of
    /// add-manager-progress).</summary>
    public static async Task<string> OpenAsync(ManagerContext context, Project project, string prompt)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(project);
        var assistant = context.Assistant;
        var folder = project.Rules;
        var start = await Task.Run(() => assistant.StartIn(folder)).ConfigureAwait(true);
        if (!start.Possible)
        {
            context.Log.Warning("opencode", "OpenCode not found; prompt not sent: " + prompt);
            return "OpenCode not found – Settings › Assistant has the download link.";
        }

        context.Shell.CopyText(prompt);
        if (start.Url is { } url)
        {
            context.Shell.OpenUrl(url);
        }
        else
        {
            context.Shell.Start(start.Program!, [project.Rules], project.Rules);
        }

        context.Log.Info("opencode", $"opened {(start.Url is null ? start.Program : "OpenCode Desktop")} in {project.Rules}: {prompt}");
        return $"OpenCode opens {project.Rules}. The prompt is on the clipboard – paste it there. If the folder does not open, open it in OpenCode yourself.";
    }
}

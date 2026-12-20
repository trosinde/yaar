using System.ComponentModel;
using Yaar.Core;

namespace Yaar.Manager.Core;

/// <summary>"Improve in OpenCode" and "Add cases" (requirement "Improve and add cases in OpenCode", design D5): opens
/// OpenCode in the project's rule folder and puts the prompt for the skill on the clipboard.</summary>
public static class OpenCodeLauncher
{
    /// <summary>Opens OpenCode for <paramref name="prompt"/> in the rule folder of <paramref name="project"/>.</summary>
    public static Task<string> OpenAsync(ManagerContext context, Project project, string prompt)
    {
        ArgumentNullException.ThrowIfNull(project);
        return OpenAsync(context, project.Rules, prompt);
    }

    /// <summary>Opens OpenCode for <paramref name="prompt"/> in <paramref name="folder"/>; returns the message for the user.
    /// OpenCode is looked for on the thread pool (installed programs, <c>PATH</c>); clipboard and start run on the caller's
    /// thread (design D4 of add-manager-progress).</summary>
    public static async Task<string> OpenAsync(ManagerContext context, string folder, string prompt)
    {
        ArgumentNullException.ThrowIfNull(context);
        var assistant = context.Assistant;
        var start = await Task.Run(() => assistant.StartIn(folder, prompt)).ConfigureAwait(true);
        if (!start.Possible)
        {
            context.Log.Warning("opencode", "OpenCode not found; prompt not sent: " + prompt);
            return "OpenCode not found – Settings › OpenCode has the download link and a field for its path.";
        }

        context.Shell.CopyText(prompt);
        try
        {
            if (start.Url is { } url)
            {
                context.Shell.OpenUrl(url);
            }
            else
            {
                context.Shell.Start(start.Program!, [folder], folder);
            }
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            context.Log.Warning("opencode", $"not opened with {start.Url ?? start.Program}", ex);
            return $"OpenCode did not open: {ex.Message} The prompt is on the clipboard; choose another way to open it in Settings › OpenCode.";
        }

        context.Log.Info("opencode", $"opened {(start.Url is null ? start.Program : "OpenCode Desktop")} in {folder}: {prompt}");
        return start.HasPrompt
            ? $"OpenCode opens {folder} with the prompt filled in; send it there. If it is missing, paste it from the clipboard."
            : $"OpenCode opens {folder}. The prompt is on the clipboard – paste it there. If the folder does not open, open it in OpenCode yourself.";
    }
}

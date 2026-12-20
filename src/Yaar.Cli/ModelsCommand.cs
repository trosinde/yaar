using System.Globalization;
using Yaar.Application;
using Yaar.Core.Models;

namespace Yaar.Cli;

/// <summary><c>yaar models list</c> (spec <c>model-access</c>).</summary>
internal static class ModelsCommand
{
    /// <summary><c>yaar models copilot on|off</c>: offers the models of the user's GitHub Copilot license as
    /// <c>copilot/…</c> next to the endpoint's (change add-copilot-provider). Changes only that key of the file.</summary>
    private static int SwitchCopilot(string file, bool on, TextWriter output)
    {
        if (!ModelService.SetCopilot(file, on))
        {
            output.WriteLine($"error: settings file not found: {file}; run yaar setup first");
            return 1;
        }

        output.WriteLine(on
            ? $"GitHub Copilot models on ({file}). They appear as copilot/<id> in yaar models list; sign in with: yaar models copilot login (or set {ModelService.CopilotTokenVariable})."
            : $"GitHub Copilot models off ({file}).");
        return 0;
    }

    /// <summary><c>yaar models copilot login</c>: GitHub sign-in for Copilot with a code in the browser (change
    /// add-copilot-sign-in); switches Copilot on when it is off.</summary>
    private static int CopilotLogin(ModelService models, string file, TextWriter output)
    {
        if (!File.Exists(file))
        {
            output.WriteLine($"error: settings file not found: {file}; run yaar setup first");
            return 1;
        }

        if (!ModelService.CopilotEnabled(file))
        {
            SwitchCopilot(file, on: true, output);
        }

        try
        {
            var account = models.SignInCopilot(file, (page, code) => ShowCode(page, code, output));
            output.WriteLine(account is null
                ? "Already signed in to GitHub Copilot on this computer."
                : $"Signed in to GitHub Copilot as {account}. Check the models: yaar models list");
            return 0;
        }
        catch (InvalidOperationException ex)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    /// <summary>Shows the page and code of the GitHub sign-in and opens the page.</summary>
    internal static void ShowCode(string page, string code, TextWriter output)
    {
        output.WriteLine(code.Length == 0
            ? $"  Open {page} and sign in to GitHub."
            : $"  Open {page} and enter the code {code}");
        output.WriteLine("  Waiting until you confirmed it in the browser ...");
        ModelAccess.OpenBrowser(page);
    }

    /// <summary>Runs a models command; returns the exit code, or null for an unknown command.</summary>
    public static int? Run(
        string[] args,
        TextWriter output,
        Func<string, string?> environment,
        HttpMessageHandler? handler = null,
        IKeyStore? store = null,
        TextReader? input = null)
    {
        string? file = null;
        var positional = new List<string>();
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--models" && i + 1 < args.Length)
            {
                file = args[++i];
            }
            else if (args[i] is "--project" or "--projects-file" && i + 1 < args.Length)
            {
                options[args[i]] = args[++i];
            }
            else if (args[i].StartsWith("--", StringComparison.Ordinal))
            {
                return null;
            }
            else
            {
                positional.Add(args[i]);
            }
        }

        var models = new ModelService(new YaarEnvironment(environment, store, handler));
        if (positional is ["copilot", "on" or "off"])
        {
            return SwitchCopilot(models.SettingsPath(file), positional[1] == "on", output);
        }

        if (positional is ["copilot", "login"])
        {
            return CopilotLogin(models, models.SettingsPath(file), output);
        }

        if (positional is not (["list"] or ["select"] or ["key", "set"] or ["key", "clear"]))
        {
            return null;
        }

        try
        {
            var variable = models.KeyVariable(file);
            if (positional[0] == "key")
            {
                return Key(models, positional[1], variable, output, input);
            }

            if (positional[0] == "select")
            {
                return Select(options, file, output, environment, handler, store, input ?? Console.In);
            }

            var catalog = models.Catalog(file);
            foreach (var model in catalog.Models)
            {
                output.WriteLine(string.Join("  ",
                    model.Id,
                    Number(model.MaxInputTokens),
                    Number(model.MaxOutputTokens),
                    model.Price?.ToString() ?? "no price"));
            }

            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or HttpRequestException or TaskCanceledException
            or PlatformNotSupportedException or System.ComponentModel.Win32Exception)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static int Select(
        Dictionary<string, string> options, string? modelsFile, TextWriter output, Func<string, string?> environment,
        HttpMessageHandler? handler, IKeyStore? store, TextReader input)
    {
        if (!options.TryGetValue("--project", out var name))
        {
            output.WriteLine("error: name the project: yaar models select --project <name>");
            return 1;
        }

        var projects = new ProjectService(new YaarEnvironment(environment, store, handler));
        var project = ProjectService.Find(projects.ProjectsFile(options.GetValueOrDefault("--projects-file")), name);
        output.WriteLine($"Models for the gym of project '{name}' ({project.Rules})");
        if (ModelSelection.LoadCatalog(output, environment, handler, store, modelsFile) is not { } catalog)
        {
            return 1;
        }

        ModelSelection.Run(project.Rules, catalog, output, input);
        return 0;
    }

    private static int Key(ModelService models, string action, string variable, TextWriter output, TextReader? input)
    {
        if (!models.HasKeyStore)
        {
            output.WriteLine("error: the credential store is only available on Windows");
            return 1;
        }

        if (action == "clear")
        {
            output.WriteLine(models.ClearKey(variable) ? "Key removed." : "No key was stored.");
            return 0;
        }

        var secret = (input ?? Console.In).ReadLine()?.Trim();
        if (string.IsNullOrEmpty(secret))
        {
            output.WriteLine("error: no key on standard input");
            return 1;
        }

        models.StoreKey(variable, secret);
        output.WriteLine("Key stored.");
        return 0;
    }

    private static string Number(long? value) =>
        value?.ToString(CultureInfo.InvariantCulture) ?? "-";
}

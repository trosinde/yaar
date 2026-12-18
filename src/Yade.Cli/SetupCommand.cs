using System.Globalization;
using System.Reflection;
using System.Text.Json.Nodes;
using Yade.Core;
using Yade.Core.Models;

namespace Yade.Cli;

/// <summary><c>yade setup</c>: skills for OpenCode and Copilot CLI, model settings, first project, PATH
/// (change add-release, decision 26). A first step; later the tray manager does this.</summary>
internal static class SetupCommand
{
    private static readonly string[] Options = ["--skills-dir", "--models-file", "--projects-file", "--skills-source"];

    /// <summary>Folder both OpenCode and Copilot CLI read personal skills from.</summary>
    public static string DefaultSkillsFolder =>
        Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".agents", "skills");

    /// <summary>Runs <c>yade setup</c>; returns the exit code, or null for unknown options.</summary>
    public static int? Run(
        string[] args, TextWriter output, TextReader input, Func<string, string?> environment,
        HttpMessageHandler? handler = null, IKeyStore? store = null)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        var addToPath = true;
        for (var i = 0; i < args.Length; i++)
        {
            if (Array.IndexOf(Options, args[i]) >= 0 && i + 1 < args.Length)
            {
                options[args[i]] = args[++i];
            }
            else if (args[i] == "--no-path")
            {
                addToPath = false;
            }
            else
            {
                return null;
            }
        }

        try
        {
            output.WriteLine($"YADE {Version} setup");
            Heading(output, "1/5  Skills");
            InstallSkills(options.GetValueOrDefault("--skills-source") ?? Path.Join(AppContext.BaseDirectory, "skills"),
                options.GetValueOrDefault("--skills-dir") ?? DefaultSkillsFolder, output);
            var modelsFile = ModelSettings.ResolvePath(options.GetValueOrDefault("--models-file"), environment);
            var keyVariable = File.Exists(modelsFile) ? ModelSettings.Load(modelsFile).ApiKeyEnvironmentVariable : ModelSettings.DefaultKeyVariable;
            Heading(output, "2/5  Model source");
            var endpoint = ModelSource(modelsFile, output, input);
            Heading(output, "3/5  API key and endpoint");
            if (endpoint)
            {
                ApiKeyStep(keyVariable, output, input, environment, store);
                ModelSettingsFile(modelsFile, output, input);
            }
            else
            {
                output.WriteLine("Skipped: only GitHub Copilot is used.");
            }

            Heading(output, "4/5  Model check");
            CheckModels(modelsFile, output, input, environment, handler, store);
            Heading(output, "5/5  Project and PATH");
            var added = FirstProject(ProjectSettings.ResolvePath(options.GetValueOrDefault("--projects-file"), environment), modelsFile,
                output, input, environment, handler, store);
            RuleFolders(ProjectSettings.ResolvePath(options.GetValueOrDefault("--projects-file"), environment), modelsFile,
                added, output, input, environment, handler, store);
            if (addToPath)
            {
                AddToPath(output, input);
            }

            output.WriteLine();
            output.WriteLine("Done. Open OpenCode or Copilot CLI and ask: \"show my YADE projects\". Step by step: docs/try-it.md.");
            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static void Heading(TextWriter output, string title)
    {
        output.WriteLine();
        output.WriteLine($"== {title} ==");
    }

    private static string Informational =>
        typeof(SetupCommand).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    public static string Version => Informational.Split('+')[0];

    /// <summary>Version with the short commit, e.g. <c>0.0.0-dev+3b37958</c>.</summary>
    public static string FullVersion => Commit is { } c ? Version + "+" + c : Version;

    /// <summary>Short commit the build came from (the SDK appends it to the informational version), or null.</summary>
    public static string? Commit => Informational.Split('+') is [_, var sha, ..] && sha.Length > 0 ? sha[..Math.Min(7, sha.Length)] : null;

    /// <summary><c>yade 0.0.0-dev+7410756 (built 2026-12-18 07:14, C:\...\yade.exe)</c>: version, commit, time of the
    /// running file and its path, so a rebuilt or a stale copy on the PATH is visible at once.</summary>
    public static string Describe()
    {
        var path = Environment.ProcessPath;
        var built = path is not null && File.Exists(path)
            ? File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
            : "unknown";
        return $"yade {Version}{(Commit is { } c ? "+" + c : "")} (built {built}, {path ?? "unknown path"})";
    }

    internal static void InstallSkills(string source, string target, TextWriter output)
    {
        if (!Directory.Exists(source))
        {
            throw new InvalidOperationException($"skills not found next to yade: {source}");
        }

        foreach (var skill in Directory.EnumerateDirectories(source).Where(d => File.Exists(Path.Join(d, "SKILL.md"))).Order(StringComparer.Ordinal))
        {
            var folder = Path.Join(target, Path.GetFileName(skill));
            Directory.CreateDirectory(folder);
            File.Copy(Path.Join(skill, "SKILL.md"), Path.Join(folder, "SKILL.md"), overwrite: true);
            output.WriteLine($"  {Path.GetFileName(skill),-12} -> {folder}");
        }

        foreach (var retired in RetiredSkills.Select(name => Path.Join(target, name)).Where(Directory.Exists))
        {
            Directory.Delete(retired, recursive: true);
            output.WriteLine($"  {Path.GetFileName(retired),-12} removed (renamed)");
        }
    }

    /// <summary>Skills of earlier versions that were renamed; setup removes them so agents do not see both.</summary>
    private static readonly string[] RetiredSkills = ["yade-develop"];

    private static void ModelSettingsFile(string file, TextWriter output, TextReader input)
    {
        var exists = File.Exists(file);
        var current = exists ? ModelSettings.Load(file).BaseUrl?.AbsoluteUri.TrimEnd('/') : null;
        exists = current is not null;
        output.Write(exists
            ? $"Model endpoint URL (host is enough), empty keeps {current}: "
            : "Model endpoint URL in the OpenAI format (host is enough, e.g. https://llm.example.local), empty to skip: ");
        var url = input.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(url))
        {
            output.WriteLine();
            output.WriteLine(exists ? $"Model settings: {file} (kept)" : $"Model settings skipped; create {file} later (docs/model-access.md).");
            return;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0)
        {
            throw new ArgumentException("model endpoint: expected an http or https URL without credentials");
        }

        // Reconfiguring keeps prices and the key variable of the existing file.
        var json = File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file), documentOptions: new() { AllowTrailingCommas = true, CommentHandling = System.Text.Json.JsonCommentHandling.Skip })!.AsObject() : new JsonObject
        {
            ["apiKeyEnv"] = ModelSettings.DefaultKeyVariable,
            ["prices"] = new JsonObject(),
        };
        json["baseUrl"] = ModelSettings.Normalize(uri);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        File.WriteAllText(file, json.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        output.WriteLine($"Model settings written: {file} (endpoint {ModelSettings.Normalize(uri)}). Add prices per model there.");
    }

    /// <summary>Asks where the models come from: the API key endpoint, the user's GitHub Copilot license, or both
    /// (change add-copilot-provider). Enter keeps the current choice; returns true when the endpoint is used.</summary>
    internal static bool ModelSource(string file, TextWriter output, TextReader input)
    {
        var settings = File.Exists(file) ? ModelSettings.Load(file) : null;
        var current = settings is null ? 1 : settings.Copilot ? settings.Endpoint ? 3 : 2 : 1;
        output.WriteLine("  1  API key and model endpoint (OpenAI format)");
        output.WriteLine("  2  GitHub Copilot (your own license; YADE signs you in with a code in the browser)");
        output.WriteLine("  3  both; the endpoint first, Copilot only when an endpoint call fails");
        output.Write($"Model source, Enter keeps {current}: ");
        var answer = input.ReadLine()?.Trim();
        var choice = answer is "1" or "2" or "3" ? answer[0] - '0' : current;
        if (!string.IsNullOrEmpty(answer) && answer is not ("1" or "2" or "3"))
        {
            output.WriteLine($"  Not accepted: {answer}; keeping {current}.");
        }

        var copilot = choice is 2 or 3;
        if (settings is not null || copilot)
        {
            var json = File.Exists(file)
                ? JsonNode.Parse(File.ReadAllText(file), documentOptions: new() { AllowTrailingCommas = true, CommentHandling = System.Text.Json.JsonCommentHandling.Skip })!.AsObject()
                : new JsonObject { ["apiKeyEnv"] = ModelSettings.DefaultKeyVariable, ["prices"] = new JsonObject() };
            json["copilot"] = new JsonObject { ["enabled"] = copilot };
            // Copilot only switches the endpoint off but keeps its URL, so choosing 1 or 3 later needs no URL again
            // (change fix-setup-keeps-endpoint).
            if (choice == 2 && json.ContainsKey("baseUrl"))
            {
                json["endpoint"] = new JsonObject { ["enabled"] = false };
            }
            else
            {
                json.Remove("endpoint");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            File.WriteAllText(file, json.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }

        output.WriteLine(choice switch
        {
            1 => "  Model source: endpoint.",
            2 when settings?.BaseUrl is { } kept => $"  Model source: GitHub Copilot. The endpoint {kept.AbsoluteUri.TrimEnd('/')} stays in the settings, switched off; choose 3 to use it again.",
            2 => "  Model source: GitHub Copilot.",
            _ => "  Model source: endpoint and GitHub Copilot.",
        });
        return choice != 2;
    }

    /// <summary>Asks for the API key (first step); with a key already present, an empty answer keeps it.</summary>
    private static void ApiKeyStep(string variable, TextWriter output, TextReader input, Func<string, string?> environment, IKeyStore? store)
    {
        var target = ProtectedKeyStore.Target(variable);
        var fromEnvironment = !string.IsNullOrWhiteSpace(environment(variable));
        var stored = !string.IsNullOrWhiteSpace(store?.Read(target));
        if (store is null)
        {
            output.WriteLine(fromEnvironment ? $"API key: from environment variable {variable}" : $"API key: set the environment variable {variable}.");
            return;
        }

        output.Write(stored || fromEnvironment
            ? "API key for the model endpoint (stored encrypted), empty keeps the current key: "
            : "API key for the model endpoint (stored encrypted), empty to skip: ");
        var secret = input.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(secret))
        {
            output.WriteLine();
            return;
        }

        store.Write(target, secret);
        output.WriteLine("  Key stored.");
    }

    /// <summary>Lists the models of the endpoint and probes each one with a tiny request.</summary>
    private static void CheckModels(
        string file, TextWriter output, TextReader input, Func<string, string?> environment, HttpMessageHandler? handler, IKeyStore? store)
    {
        if (!File.Exists(file))
        {
            return;
        }

        var settings = ModelSettings.Load(file);
        string key;
        try
        {
            key = ModelAccess.ReadKey(settings, environment, store);
        }
        catch (InvalidOperationException)
        {
            output.WriteLine($"  Model check skipped: no API key. Set {settings.ApiKeyEnvironmentVariable} or run: yade models key set");
            return;
        }

        using var http = handler is null ? new HttpClient { Timeout = TimeSpan.FromSeconds(60) } : new HttpClient(handler, disposeHandler: false);
        try
        {
            if (settings.Copilot)
            {
                CopilotSignIn(settings, http, key, output, input, environment);
            }

            using var access = new ModelAccess(settings, http, key, environment);
            var all = access.Catalog();
            var gateway = access.Gateway();
            var endpointModels = all.Models.Where(m => !m.Id.StartsWith(Yade.Copilot.CopilotBackend.ModelPrefix, StringComparison.Ordinal)).ToList();
            if (settings.Endpoint)
            {
                output.WriteLine($"  Endpoint: {settings.RequireBaseUrl().AbsoluteUri.TrimEnd('/')}  ({endpointModels.Count} models listed)");
            }

            if (settings.Copilot)
            {
                output.WriteLine($"  GitHub Copilot: {all.Models.Count - endpointModels.Count} models (not probed; each call counts against your Copilot plan)");
            }

            if (endpointModels.Count == 0)
            {
                return;
            }

            output.WriteLine();
            var checks = endpointModels.Select(m => (Model: m, Task: TimedProbe(gateway, m))).ToList();
            var width = Math.Max(5, endpointModels.Max(m => m.Id.Length));
            output.WriteLine($"  {"Model".PadRight(width)}  Status  Time");
            var available = 0;
            foreach (var (model, task) in checks)
            {
                var (problem, seconds) = task.GetAwaiter().GetResult();
                available += problem is null ? 1 : 0;
                output.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"  {model.Id.PadRight(width)}  {(problem is null ? "OK  " : "FAIL")}    {seconds,4:0.0}s{(problem is null ? "" : "  " + problem)}"));
            }

            output.WriteLine();
            output.WriteLine($"  {available} of {endpointModels.Count} models available.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or TaskCanceledException)
        {
            var (what, hint) = Explain(ex, settings.BaseUrl ?? new Uri("https://api.githubcopilot.com/"));
            output.WriteLine($"  FAILED: {what}");
            output.WriteLine($"  {hint}");
            output.WriteLine("  No model was tested. Fix this, then run 'yade setup' again (the key and URL are kept with an empty answer).");
        }
    }

    /// <summary>Offers the GitHub sign-in for Copilot when nobody is signed in (change add-copilot-sign-in).</summary>
    private static void CopilotSignIn(
        ModelSettings settings, HttpClient http, string key, TextWriter output, TextReader input, Func<string, string?> environment)
    {
        using var access = new ModelAccess(settings, http, key, environment);
        if (!access.CopilotNeedsSignIn())
        {
            return;
        }

        output.Write("  You are not signed in to GitHub Copilot on this computer. Sign in now with a code in the browser? [Y/n] ");
        var answer = input.ReadLine()?.Trim();
        if (answer is null || answer.StartsWith('n') || answer.StartsWith('N'))
        {
            output.WriteLine();
            output.WriteLine("  Not signed in. Later: yade models copilot login");
            return;
        }

        output.WriteLine($"  Signed in to GitHub Copilot as {access.SignInCopilot(output)}.");
    }

    internal static (string What, string Hint) Explain(Exception ex, Uri url)
    {
        var host = url.Host;
        if (ex is TaskCanceledException)
        {
            return ($"{host} did not answer in time.", "Check the network or VPN connection.");
        }

        if (ex is HttpRequestException { InnerException: System.Net.Sockets.SocketException socket })
        {
            return socket.SocketErrorCode switch
            {
                System.Net.Sockets.SocketError.HostNotFound or System.Net.Sockets.SocketError.NoData or System.Net.Sockets.SocketError.TryAgain =>
                    ($"The host name {host} cannot be resolved (DNS).",
                     "Usually you are not in the company network or VPN, or the host name is wrong. Test: nslookup " + host),
                System.Net.Sockets.SocketError.ConnectionRefused or System.Net.Sockets.SocketError.TimedOut or System.Net.Sockets.SocketError.NetworkUnreachable
                    or System.Net.Sockets.SocketError.HostUnreachable =>
                    ($"{host} is not reachable ({socket.SocketErrorCode}).", "Check the network, VPN or proxy."),
                _ => ($"Connection to {host} failed ({socket.SocketErrorCode}).", "Check the network, VPN or proxy."),
            };
        }

        if (ex.Message.StartsWith("GitHub Copilot models not available", StringComparison.Ordinal))
        {
            return (ex.InnerException?.Message.Contains(Yade.Copilot.CopilotBackend.NotSignedIn, StringComparison.Ordinal) == true
                    ? "You are not signed in to GitHub Copilot on this computer."
                    : ex.Message,
                "Sign in: yade models copilot login (a code in the browser), or set YADE_COPILOT_TOKEN; then run 'yade setup' again.");
        }

        if (ex.Message.StartsWith("model endpoint answered 401", StringComparison.Ordinal) || ex.Message.StartsWith("model endpoint answered 403", StringComparison.Ordinal))
        {
            return ($"The endpoint rejected the API key ({ex.Message["model endpoint answered ".Length..][..3]}).", "Enter a valid key: run 'yade setup' and type the key at step 2.");
        }

        if (ex.Message.StartsWith("model endpoint answered 404", StringComparison.Ordinal))
        {
            return ("The endpoint has no model list at this URL (404).", $"Check the URL; expected {url.AbsoluteUri}models. A host alone is enough.");
        }

        return (ex.Message, "Check the URL, the key and the network.");
    }

    private static async Task<(string? Problem, double Seconds)> TimedProbe(ModelGateway gateway, ModelInfo model)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var problem = await gateway.ProbeAsync(model).ConfigureAwait(false);
        return (problem, watch.Elapsed.TotalSeconds);
    }

    /// <summary>Adds the first project with the dialogue; returns its name, or null when none was added.</summary>
    private static string? FirstProject(
        string file, string modelsFile, TextWriter output, TextReader input, Func<string, string?> environment,
        HttpMessageHandler? handler, IKeyStore? store)
    {
        if (ProjectSettings.Load(file).Count > 0)
        {
            output.WriteLine($"Projects: {file} (kept; yade projects lists them)");
            return null;
        }

        output.Write("First project name, empty to skip: ");
        var name = input.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            output.WriteLine();
            output.WriteLine("Project skipped; add one later with: yade projects add (it asks for the rest)");
            return null;
        }

        ProjectsCommand.Run(["add", name, "--projects-file", file, "--models-file", modelsFile], output, environment, input, handler, store);
        return name;
    }

    /// <summary>Default model of every project's rule folder; the project added in this run was asked in its dialogue.</summary>
    private static void RuleFolders(
        string file, string modelsFile, string? added, TextWriter output, TextReader input, Func<string, string?> environment,
        HttpMessageHandler? handler, IKeyStore? store)
    {
        ModelCatalog? catalog = null;
        var loaded = false;
        foreach (var project in ProjectSettings.Load(file).Where(p => p.Name != added))
        {
            ModelSelection.AskDefaultModel("Project " + project.Name, project.Rules, () =>
            {
                if (!loaded)
                {
                    catalog = ModelSelection.LoadCatalog(output, environment, handler, store, modelsFile);
                    loaded = true;
                }

                return catalog;
            }, output, input);
        }
    }

    private static void AddToPath(TextWriter output, TextReader input)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var folder = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        var path = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? "";
        if (path.Split(';').Any(p => p.TrimEnd(Path.DirectorySeparatorChar).Equals(folder, StringComparison.OrdinalIgnoreCase)))
        {
            output.WriteLine($"PATH already contains {folder}");
            return;
        }

        output.Write($"Add {folder} to your PATH so the skills can run yade? [y/N] ");
        if (input.ReadLine()?.Trim().ToUpperInvariant() is "Y" or "YES")
        {
            Environment.SetEnvironmentVariable("PATH", path.Length == 0 ? folder : path.TrimEnd(';') + ";" + folder, EnvironmentVariableTarget.User);
            output.WriteLine("PATH updated; open a new terminal.");
        }
        else
        {
            output.WriteLine();
        }
    }
}

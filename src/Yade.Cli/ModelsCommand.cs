using System.Globalization;
using Yade.Core.Models;

namespace Yade.Cli;

/// <summary><c>yade models list</c> (spec <c>model-access</c>).</summary>
internal static class ModelsCommand
{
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
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--models" && i + 1 < args.Length)
            {
                file = args[++i];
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

        if (positional is not (["list"] or ["key", "set"] or ["key", "clear"]))
        {
            return null;
        }

        try
        {
            var settings = ModelSettings.Load(ModelSettings.ResolvePath(file, environment));
            if (positional[0] == "key")
            {
                return Key(positional[1], settings.ApiKeyEnvironmentVariable, output, store, input);
            }

            var key = ApiKey.Read(settings.ApiKeyEnvironmentVariable, environment, store);
            using var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
            var catalog = ModelCatalog.LoadAsync(settings, http, key).GetAwaiter().GetResult();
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

    private static int Key(string action, string variable, TextWriter output, IKeyStore? store, TextReader? input)
    {
        if (store is null)
        {
            output.WriteLine("error: the credential store is only available on Windows");
            return 1;
        }

        var target = WindowsCredentialStore.Target(variable);
        if (action == "clear")
        {
            output.WriteLine(store.Delete(target) ? "Key removed." : "No key was stored.");
            return 0;
        }

        var secret = (input ?? Console.In).ReadLine()?.Trim();
        if (string.IsNullOrEmpty(secret))
        {
            output.WriteLine("error: no key on standard input");
            return 1;
        }

        store.Write(target, secret);
        output.WriteLine("Key stored.");
        return 0;
    }

    private static string Number(long? value) =>
        value?.ToString(CultureInfo.InvariantCulture) ?? "-";
}

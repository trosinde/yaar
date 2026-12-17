using System.Globalization;
using Yade.Core.Models;

namespace Yade.Cli;

/// <summary><c>yade models list</c> (spec <c>model-access</c>).</summary>
internal static class ModelsCommand
{
    /// <summary>Runs a models command; returns the exit code, or null for an unknown command.</summary>
    public static int? Run(string[] args, TextWriter output, Func<string, string?> environment, HttpMessageHandler? handler = null)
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

        if (positional is not ["list"])
        {
            return null;
        }

        try
        {
            var settings = ModelSettings.Load(ModelSettings.ResolvePath(file, environment));
            var key = ApiKey.Read(settings.ApiKeyEnvironmentVariable, environment);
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
        catch (Exception ex) when (ex is InvalidOperationException or IOException or HttpRequestException or TaskCanceledException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static string Number(long? value) =>
        value?.ToString(CultureInfo.InvariantCulture) ?? "-";
}

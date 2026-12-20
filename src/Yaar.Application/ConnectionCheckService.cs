using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Application;

/// <summary>Result of one repository in a connection test: branches, or the problem in words.</summary>
public sealed record RepositoryConnection(string Url, bool Ok, string? DefaultBranch, int Branches, int? OpenPullRequests, string? Problem);

/// <summary>Result of the model endpoint in a connection test: the model names, or the problem in words.</summary>
public sealed record ModelConnection(bool Ok, IReadOnlyList<string> Models, string? Problem);

/// <summary>Connection test of a project with its own secrets (change add-web-client, design D1): the token and the API
/// key come from the caller, never from the process environment, so several projects in one process never see each
/// other's secrets.</summary>
public sealed class ConnectionCheckService(HttpMessageHandler? handler = null)
{
    private readonly HttpMessageHandler? _handler = handler;

    /// <summary>Checks a repository on Azure DevOps Server with the project's access token.</summary>
    public RepositoryConnection CheckRepository(string url, string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        if (string.IsNullOrWhiteSpace(token))
        {
            return new RepositoryConnection(url, false, null, 0, null, "no access token stored for this project");
        }

        var environment = new YaarEnvironment(name => name == AzureDevOpsHost.TokenVariable ? token : null, null, _handler);
        try
        {
            var check = new ProjectService(environment).CheckCodeRepository(url);
            return new RepositoryConnection(url, true, check.DefaultBranch, check.Branches.Count, check.OpenPullRequests, check.PullRequestProblem);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or IOException or System.Net.Sockets.SocketException or UriFormatException or NotSupportedException)
        {
            return new RepositoryConnection(url, false, null, 0, null, Redact(ex.Message, token));
        }
    }

    /// <summary>Lists the models of an OpenAI-format endpoint with the project's API key.</summary>
    public ModelConnection CheckModels(Uri endpoint, string key)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        if (string.IsNullOrWhiteSpace(key))
        {
            return new ModelConnection(false, [], "no API key stored for this project");
        }

        var settings = new ModelSettings(endpoint, ModelSettings.DefaultKeyVariable, new Dictionary<string, ModelPrice>());
        var environment = new YaarEnvironment(_ => null, null, _handler);
        try
        {
            using var access = environment.OpenModels(settings, key, TimeSpan.FromSeconds(30));
            var models = access.Catalog().Models.Select(m => m.Id).ToList();
            return new ModelConnection(true, models, null);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or IOException or System.Net.Sockets.SocketException or UriFormatException or NotSupportedException)
        {
            return new ModelConnection(false, [], Redact(ex.Message, key));
        }
    }

    private static string Redact(string message, string secret) =>
        secret.Length == 0 ? message : message.Replace(secret, "***", StringComparison.Ordinal);
}

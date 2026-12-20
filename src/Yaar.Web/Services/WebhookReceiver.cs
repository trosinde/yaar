using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Yaar.Web.Data;

namespace Yaar.Web.Services;

/// <summary>What a service hook call asks for: a pull request of a repository, or nothing to do and why.</summary>
public sealed record WebhookRequest(string? Repository, int PullRequest, string Title, string? Ignored);

/// <summary>The webhook of a project (change add-web-webhook): Azure DevOps Server sends "Pull request created" and "Pull
/// request updated" to <c>/hooks/&lt;project&gt;</c> with the project's secret as header <c>X-YAAR-Secret</c> or as
/// basic-auth password. Only the pull request id and the repository are read from the call; the pull request itself is
/// fetched from Azure DevOps with the project's token.</summary>
public static class WebhookReceiver
{
    public const string SecretHeader = "X-YAAR-Secret";

    /// <summary>A new secret: 32 random characters.</summary>
    public static string NewSecret() =>
        RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789", 32);

    /// <summary>True when the call carries the secret, compared in constant time.</summary>
    public static bool Authorized(IHeaderDictionary headers, string secret)
    {
        ArgumentNullException.ThrowIfNull(headers);
        if (string.IsNullOrEmpty(secret))
        {
            return false;
        }

        var offered = headers[SecretHeader].ToString();
        var authorization = headers.Authorization.ToString();
        if (offered.Length == 0 && authorization.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var pair = Encoding.UTF8.GetString(Convert.FromBase64String(authorization[6..].Trim()));
                offered = pair[(pair.IndexOf(':', StringComparison.Ordinal) + 1)..];
            }
            catch (FormatException)
            {
                return false;
            }
        }

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(offered), Encoding.UTF8.GetBytes(secret));
    }

    /// <summary>Reads a service hook call against the code repositories of the project.</summary>
    public static WebhookRequest Read(string json, IReadOnlyList<string> repositories)
    {
        ArgumentNullException.ThrowIfNull(repositories);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return new WebhookRequest(null, 0, "", "not JSON");
        }

        using (document)
        {
            var root = document.RootElement;
            var type = root.TryGetProperty("eventType", out var e) ? e.GetString() ?? "" : "";
            if (type is not ("git.pullrequest.created" or "git.pullrequest.updated"))
            {
                return new WebhookRequest(null, 0, "", $"event {type} is not a pull request created or updated");
            }

            if (!root.TryGetProperty("resource", out var resource) || resource.ValueKind != JsonValueKind.Object)
            {
                return new WebhookRequest(null, 0, "", "no resource");
            }

            var status = resource.TryGetProperty("status", out var s) ? s.GetString() : "active";
            if (!string.Equals(status, "active", StringComparison.OrdinalIgnoreCase))
            {
                return new WebhookRequest(null, 0, "", $"pull request is {status}");
            }

            var id = resource.TryGetProperty("pullRequestId", out var p) && p.TryGetInt32(out var number) ? number : 0;
            var title = resource.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
            var remote = "";
            var name = "";
            if (resource.TryGetProperty("repository", out var repository) && repository.ValueKind == JsonValueKind.Object)
            {
                remote = repository.TryGetProperty("remoteUrl", out var r) ? r.GetString() ?? "" : "";
                name = repository.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            }

            var match = repositories.FirstOrDefault(c => string.Equals(c.TrimEnd('/'), remote.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
                ?? repositories.FirstOrDefault(c => name.Length > 0 && c.TrimEnd('/').EndsWith("/_git/" + name, StringComparison.OrdinalIgnoreCase));
            return id <= 0 ? new WebhookRequest(null, 0, title, "no pull request id")
                : match is null ? new WebhookRequest(null, id, title, "repository is not one of the project's code repositories")
                : new WebhookRequest(match, id, title, null);
        }
    }

    /// <summary>The address of the project's webhook as Azure DevOps needs it.</summary>
    public static string Address(HttpRequest request, WebProject project)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(project);
        return $"{request.Scheme}://{request.Host}/hooks/{Uri.EscapeDataString(project.Name)}";
    }
}

using System.Text.Json;
using Microsoft.Copilot;
using Microsoft.Copilot.Rpc;
using Microsoft.Extensions.AI;
using Yaar.Core.Models;

namespace Yaar.Copilot;

/// <summary>Models of the user's GitHub Copilot license through the Copilot SDK (change add-copilot-provider). Each call
/// is its own session with YAAR's system prompt, only YAAR's read tools and every other permission refused.</summary>
public sealed class CopilotBackend : IModelBackend, IAsyncDisposable
{
    public const string ModelPrefix = "copilot/";

    /// <summary>Optional GitHub token; without it the sign-in stored on this computer is used (yaar models copilot
    /// login or the Copilot CLI).</summary>
    public const string TokenVariable = "YAAR_COPILOT_TOKEN";

    private static readonly TimeSpan CallTimeout = TimeSpan.FromMinutes(5);
    private readonly CopilotClient _client;
    private readonly string _workingDirectory;
    private readonly IReadOnlyDictionary<string, ModelPrice> _prices;
    private readonly Lazy<Task> _started;

    public CopilotBackend(Func<string, string?> environment, IReadOnlyDictionary<string, ModelPrice>? prices = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        _prices = prices ?? new Dictionary<string, ModelPrice>();
        _workingDirectory = Path.Join(Path.GetTempPath(), "yaar-copilot", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_workingDirectory);
        var options = new CopilotClientOptions { Mode = CopilotClientMode.CodingAgent };
        if (environment(TokenVariable) is { Length: > 0 } token)
        {
            options.GitHub.Token = token;
        }

        _client = new CopilotClient(options);
        _started = new Lazy<Task>(() => _client.StartAsync(), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public string Prefix => ModelPrefix;

    public async Task<IReadOnlyList<ModelInfo>> ListModelsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await StartAsync(cancellationToken).ConfigureAwait(false);
            var models = await _client.ListModelsAsync(cancellationToken).ConfigureAwait(false);
            return [.. models.Select(m => new ModelInfo(ModelPrefix + m.Id, null, null, _prices.GetValueOrDefault(ModelPrefix + m.Id)))];
        }
        catch (RemoteRpcException ex)
        {
            throw Plain(ex);
        }
    }

    /// <summary>Whether a GitHub user is signed in for Copilot on this computer (stored sign-in or token).</summary>
    public async Task<bool> IsSignedInAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await StartAsync(cancellationToken).ConfigureAwait(false);
            var status = await _client.GetAuthStatusAsync(cancellationToken).ConfigureAwait(false);
            return status.IsAuthenticated;
        }
        catch (RemoteRpcException ex)
        {
            throw Plain(ex);
        }
    }

    /// <summary>Signs in to GitHub with the device flow of the Copilot runtime (change add-copilot-sign-in):
    /// <paramref name="showCode"/> gets the page and the one-time code, the call returns once the user confirmed it in
    /// the browser. The runtime stores the sign-in for this computer; a new <see cref="CopilotBackend"/> uses it.
    /// Returns the account's name.</summary>
    public async Task<string> SignInAsync(Action<string, string> showCode, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(showCode);
        try
        {
            await StartAsync(cancellationToken).ConfigureAwait(false);
            var authenticate = _client.Rpc.Account.Authenticate;
            var flow = await authenticate.BeginAsync(
                new AccountAuthenticateBeginRequestGitHub { Method = AuthenticateMethod.DeviceCode }, cancellationToken).ConfigureAwait(false);
            for (var step = 0; step < 5; step++)
            {
                switch (await authenticate.AdvanceAsync(flow.FlowId, cancellationToken: cancellationToken).ConfigureAwait(false))
                {
                    case AccountAuthenticateStepDeviceCode code:
                        showCode(code.VerificationUri, code.UserCode);
                        break;
                    case AccountAuthenticateStepOpenUrl open:
                        showCode(open.Url, "");
                        break;
                    case AccountAuthenticateStepCompleted done:
                        return done.Account.Label ?? done.Account.AccountId;
                    case AccountAuthenticateStepFailed failed:
                        throw new ModelUnavailableException("GitHub Copilot sign-in failed: " + failed.Message, transient: false);
                    case AccountAuthenticateStepPlaintextConsentRequired:
                        await authenticate.CancelAsync(flow.FlowId, cancellationToken).ConfigureAwait(false);
                        throw new ModelUnavailableException(
                            $"GitHub Copilot sign-in: this computer has no secure store for the sign-in; set {TokenVariable} instead", transient: false);
                    case var other:
                        throw new ModelUnavailableException($"GitHub Copilot sign-in: unexpected step '{other.Kind}'", transient: false);
                }
            }

            throw new ModelUnavailableException("GitHub Copilot sign-in did not complete", transient: false);
        }
        catch (RemoteRpcException ex)
        {
            throw Plain(ex);
        }
    }

    public async Task<GatewayResult> RunAsync(
        ModelInfo model, string system, string user, IReadOnlyList<IReadTool> tools, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(tools);
        try
        {
            return await CallAsync(model, system, user, tools, cancellationToken).ConfigureAwait(false);
        }
        catch (RemoteRpcException ex)
        {
            throw Plain(ex);
        }
    }

    private async Task<GatewayResult> CallAsync(
        ModelInfo model, string system, string user, IReadOnlyList<IReadTool> tools, CancellationToken cancellationToken)
    {
        await StartAsync(cancellationToken).ConfigureAwait(false);
        long input = 0, output = 0;
        var usageSeen = false;
        await using var session = await _client.CreateSessionAsync(Options(model, system, tools), cancellationToken).ConfigureAwait(false);
        using var usage = session.On<AssistantUsageEvent>(e =>
        {
            usageSeen = true;
            Interlocked.Add(ref input, e.Data.InputTokens ?? 0);
            Interlocked.Add(ref output, e.Data.OutputTokens ?? 0);
        });
        try
        {
            var reply = await session.SendAndWaitAsync(user + "\n\nAnswer with the JSON object only.", CallTimeout, cancellationToken)
                .ConfigureAwait(false);
            var raw = reply?.Data.Content ?? throw new InvalidOperationException($"model {model.Id} returned no message");
            var rounds = 1;
            if (ModelGateway.FindObject(raw) is null)
            {
                // Asked once more in the same session, as on the endpoint (change fix-lost-rule-answers, design D4).
                reply = await session.SendAndWaitAsync(ModelGateway.OnlyTheObject, CallTimeout, cancellationToken).ConfigureAwait(false);
                raw = reply?.Data.Content ?? "";
                rounds++;
            }

            return new GatewayResult(ModelGateway.ParseJson(model.Id, raw), raw, input, output, model.Price?.Cost(input, output), !usageSeen, rounds);
        }
        catch (Exception ex) when (ModelSpend.Note(ex, input, output, model.Price?.Cost(input, output)))
        {
            throw;
        }
    }

    public async Task<string?> ProbeAsync(ModelInfo model, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        try
        {
            await StartAsync(cancellationToken).ConfigureAwait(false);
            await using var session = await _client.CreateSessionAsync(Options(model, "Reply with: ok", []), cancellationToken).ConfigureAwait(false);
            var reply = await session.SendAndWaitAsync("Reply with: ok", TimeSpan.FromMinutes(1), cancellationToken).ConfigureAwait(false);
            return reply is null ? "no answer" : null;
        }
        catch (RemoteRpcException ex)
        {
            return Plain(ex).Message;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or TimeoutException or OperationCanceledException)
        {
            return ex.Message;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync().ConfigureAwait(false);
        try
        {
            Directory.Delete(_workingDirectory, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // an empty temporary folder; the next run uses a new one
        }
    }

    /// <summary>Session with YAAR's prompt as the whole system message, only YAAR's tools, no config discovery,
    /// an empty working folder, and every permission refused except calls of YAAR's own tools.</summary>
    private CreateSessionOptions Options(ModelInfo model, string system, IReadOnlyList<IReadTool> tools)
    {
        var functions = tools.Select(t => (AIFunction)new ReadToolFunction(t)).ToList();
        var options = new CreateSessionOptions
        {
            Model = model.Id[ModelPrefix.Length..],
            SystemMessage = new SystemMessageConfig { Mode = SystemMessageMode.Replace, Content = system },
            WorkingDirectory = _workingDirectory,
            EnableConfigDiscovery = false,
        };
        options.Tools.Definitions = [.. functions];
        options.Tools.AvailableTools = [.. tools.Select(t => t.Name)];
        options.Permissions.OnRequest = (request, _) => Task.FromResult(request.Kind == "custom-tool"
            ? PermissionDecision.ApproveOnce()
            : PermissionDecision.Reject("YAAR allows only its own read tools"));
        return options;
    }

    /// <summary>An error of the Copilot runtime as a <see cref="ModelUnavailableException"/>, so every caller
    /// reports it like other model errors instead of crashing; "not authenticated" says how to sign in.</summary>
    public static ModelUnavailableException Plain(RemoteRpcException error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error.Message.Contains("not authenticated", StringComparison.OrdinalIgnoreCase)
            ? new ModelUnavailableException(NotSignedIn, transient: false, innerException: error)
            : new ModelUnavailableException("GitHub Copilot: " + error.Message, transient: true, innerException: error);
    }

    /// <summary>Message when the Copilot runtime has no signed-in user.</summary>
    public const string NotSignedIn = "not signed in to GitHub Copilot";

    /// <summary>Starts the Copilot runtime once; later calls wait for the same start.</summary>
    private Task StartAsync(CancellationToken cancellationToken) => _started.Value.WaitAsync(cancellationToken);

    /// <summary>A YAAR read tool as a function the Copilot runtime can call; the arguments go through as JSON.</summary>
    private sealed class ReadToolFunction(IReadTool tool) : AIFunction
    {
        private readonly JsonElement _schema = JsonDocument.Parse(tool.ParametersSchema).RootElement.Clone();

        public override string Name => tool.Name;

        public override string Description => tool.Description;

        public override JsonElement JsonSchema => _schema;

        protected override ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            var json = JsonSerializer.SerializeToElement(arguments.ToDictionary(a => a.Key, a => a.Value));
            string text;
            try
            {
                text = tool.Execute(json);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or JsonException)
            {
                text = "error: " + ex.Message;
            }

            return ValueTask.FromResult<object?>(text);
        }
    }
}

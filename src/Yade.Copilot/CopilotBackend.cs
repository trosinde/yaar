using System.Text.Json;
using Microsoft.Copilot;
using Microsoft.Copilot.Rpc;
using Microsoft.Extensions.AI;
using Yade.Core.Models;

namespace Yade.Copilot;

/// <summary>Models of the user's GitHub Copilot license through the Copilot SDK (change add-copilot-provider). Each call
/// is its own session with YADE's system prompt, only YADE's read tools and every other permission refused.</summary>
public sealed class CopilotBackend : IModelBackend, IAsyncDisposable
{
    public const string ModelPrefix = "copilot/";

    /// <summary>Optional GitHub token; without it the user signed in to Copilot CLI is used.</summary>
    public const string TokenVariable = "YADE_COPILOT_TOKEN";

    private static readonly TimeSpan CallTimeout = TimeSpan.FromMinutes(5);
    private readonly CopilotClient _client;
    private readonly SemaphoreSlim _start = new(1, 1);
    private readonly string _workingDirectory;
    private readonly IReadOnlyDictionary<string, ModelPrice> _prices;
    private bool _started;

    public CopilotBackend(Func<string, string?> environment, IReadOnlyDictionary<string, ModelPrice>? prices = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        _prices = prices ?? new Dictionary<string, ModelPrice>();
        _workingDirectory = Path.Join(Path.GetTempPath(), "yade-copilot", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_workingDirectory);
        var options = new CopilotClientOptions { Mode = CopilotClientMode.CodingAgent };
        if (environment(TokenVariable) is { Length: > 0 } token)
        {
            options.GitHub.Token = token;
        }

        _client = new CopilotClient(options);
    }

    public string Prefix => ModelPrefix;

    public async Task<IReadOnlyList<ModelInfo>> ListModelsAsync(CancellationToken cancellationToken = default)
    {
        await StartAsync(cancellationToken).ConfigureAwait(false);
        var models = await _client.ListModelsAsync(cancellationToken).ConfigureAwait(false);
        return [.. models.Select(m => new ModelInfo(ModelPrefix + m.Id, null, null, _prices.GetValueOrDefault(ModelPrefix + m.Id)))];
    }

    public async Task<GatewayResult> RunAsync(
        ModelInfo model, string system, string user, IReadOnlyList<IReadTool> tools, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(tools);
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
        var reply = await session.SendAndWaitAsync(user + "\n\nAnswer with the JSON object only.", CallTimeout, cancellationToken)
            .ConfigureAwait(false);
        var raw = reply?.Data.Content ?? throw new InvalidOperationException($"model {model.Id} returned no message");
        return new GatewayResult(ModelGateway.ParseJson(model.Id, raw), raw, input, output, model.Price?.Cost(input, output), !usageSeen, 1);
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
        catch (Exception ex) when (ex is InvalidOperationException or IOException or TimeoutException or OperationCanceledException)
        {
            return ex.Message;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync().ConfigureAwait(false);
        _start.Dispose();
        try
        {
            Directory.Delete(_workingDirectory, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // an empty temporary folder; the next run uses a new one
        }
    }

    /// <summary>Session with YADE's prompt as the whole system message, only YADE's tools, no config discovery,
    /// an empty working folder, and every permission refused except calls of YADE's own tools.</summary>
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
            : PermissionDecision.Reject("YADE allows only its own read tools"));
        return options;
    }

    private async Task StartAsync(CancellationToken cancellationToken)
    {
        if (_started)
        {
            return;
        }

        await _start.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_started)
            {
                await _client.StartAsync(cancellationToken).ConfigureAwait(false);
                _started = true;
            }
        }
        finally
        {
            _start.Release();
        }
    }

    /// <summary>A YADE read tool as a function the Copilot runtime can call; the arguments go through as JSON.</summary>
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

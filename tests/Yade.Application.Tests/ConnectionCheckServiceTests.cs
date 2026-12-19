using System.Net;

namespace Yade.Application.Tests;

public sealed class ConnectionCheckServiceTests
{
    private sealed class Answer(HttpStatusCode status, string body) : HttpMessageHandler
    {
        private readonly List<HttpResponseMessage> _responses = [];

        public List<string> Authorizations { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Authorizations.Add(request.Headers.Authorization?.ToString() ?? "");
            var response = new HttpResponseMessage(status) { Content = new StringContent(body) };
            _responses.Add(response);
            return Task.FromResult(response);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _responses.ForEach(r => r.Dispose());
            }

            base.Dispose(disposing);
        }
    }

    [Fact]
    public void Models_are_listed_with_the_key_of_the_project()
    {
        using var endpoint = new Answer(HttpStatusCode.OK, """{"data":[{"id":"model-b"},{"id":"model-a"}]}""");
        var service = new ConnectionCheckService(endpoint);

        var result = service.CheckModels(new Uri("https://llm.example.local/v1"), "project-key");

        Assert.True(result.Ok);
        Assert.Equal(new[] { "model-a", "model-b" }, result.Models);
        Assert.Contains(endpoint.Authorizations, a => a.Contains("project-key", StringComparison.Ordinal));
    }

    [Fact]
    public void Models_without_a_key_say_so()
    {
        var result = new ConnectionCheckService().CheckModels(new Uri("https://llm.example.local/v1"), "");

        Assert.False(result.Ok);
        Assert.Equal("no API key stored for this project", result.Problem);
    }

    [Fact]
    public void A_refused_key_is_a_problem_and_the_key_is_not_in_it()
    {
        using var endpoint = new Answer(HttpStatusCode.Unauthorized, """{"error":"bad key project-key"}""");

        var result = new ConnectionCheckService(endpoint).CheckModels(new Uri("https://llm.example.local/v1"), "project-key");

        Assert.False(result.Ok);
        Assert.NotNull(result.Problem);
        Assert.DoesNotContain("project-key", result.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Repository_without_a_token_says_so()
    {
        var result = new ConnectionCheckService().CheckRepository("https://dev.example.local/org/project/_git/code", " ");

        Assert.False(result.Ok);
        Assert.Equal("no access token stored for this project", result.Problem);
    }

    [Fact]
    public void Repository_with_a_wrong_address_is_a_problem()
    {
        var result = new ConnectionCheckService().CheckRepository("not an address", "token");

        Assert.False(result.Ok);
        Assert.NotNull(result.Problem);
    }
}

using System.Net;
using System.Net.Http.Headers;
using PullRequestCopilotReview;
using PullRequestCopilotReview.Helpers;
using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;
using PullRequestCopilotReview.Services;

namespace PullRequestCopilotReview.Tests;

public sealed class JiraContextServiceTests
{
    [Fact]
    public void Detects_the_configured_project_key_using_metadata_precedence()
    {
        var detector = new JiraIssueKeyDetector();
        var context = Context(
            headRef: "feature/pay-17-checkout",
            title: "PAY-18 Different ticket",
            body: "See PAY-19.");

        var result = detector.Detect(context, "PAY");

        Assert.Equal("PAY-17", result);
    }

    [Theory]
    [InlineData("feature/PAYMENTS-12", "PAY", null)]
    [InlineData("feature/XPAY-12", "PAY", null)]
    [InlineData("feature/PAY-0", "PAY", null)]
    [InlineData("feature/PAY-12-extra", "PAY", "PAY-12")]
    public void Matches_only_complete_keys_for_the_configured_project(
        string headRef,
        string projectKey,
        string? expected)
    {
        var result = new JiraIssueKeyDetector().Detect(Context(headRef), projectKey);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task Skips_the_request_when_no_matching_key_exists()
    {
        var handler = new RecordingHandler(_ => throw new InvalidOperationException("HTTP should not be called."));
        var service = Service(handler, new JiraConfiguration(), Context("feature/no-ticket"));

        var result = await service.ReadAsync();

        Assert.Null(result);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Retrieves_and_maps_issue_context_with_a_bearer_token()
    {
        Uri? requestedUri = null;
        AuthenticationHeaderValue? authorization = null;
        var handler = new RecordingHandler(request =>
        {
            requestedUri = request.RequestUri;
            authorization = request.Headers.Authorization;
            return Json(HttpStatusCode.OK, """
                {
                  "key": "PAY-42",
                  "fields": {
                    "summary": "Support partial refunds",
                    "description": "Refund only the selected lines.",
                    "issuetype": {"name": "Story"},
                    "status": {"name": "In Progress"},
                    "priority": {"name": "High"},
                    "labels": ["payments", "api"],
                    "components": [{"name": "Checkout"}],
                    "fixVersions": [{"name": "2026.8"}]
                  }
                }
                """);
        });
        var service = Service(handler, new JiraConfiguration(), Context("feature/PAY-42-refunds"));

        var result = await service.ReadAsync();

        Assert.NotNull(result);
        Assert.Equal("PAY-42", result.Key);
        Assert.Equal("https://jira.example.com/jira/browse/PAY-42", result.Url);
        Assert.Equal("Support partial refunds", result.Summary);
        Assert.Equal("Refund only the selected lines.", result.Description);
        Assert.Equal("Story", result.IssueType);
        Assert.Equal("In Progress", result.Status);
        Assert.Equal("High", result.Priority);
        Assert.Equal(["payments", "api"], result.Labels);
        Assert.Equal(["Checkout"], result.Components);
        Assert.Equal(["2026.8"], result.FixVersions);
        Assert.Equal("Bearer", authorization?.Scheme);
        Assert.Equal("secret-token", authorization?.Parameter);
        Assert.StartsWith("https://jira.example.com/jira/rest/api/2/issue/PAY-42?fields=", requestedUri?.ToString());
        Assert.Contains("description", requestedUri?.Query);
    }

    [Fact]
    public async Task Converts_unsuccessful_responses_to_a_Jira_failure()
    {
        var service = Service(
            new RecordingHandler(_ => Json(HttpStatusCode.Unauthorized, "{}")),
            new JiraConfiguration(),
            Context("PAY-42"));

        var exception = await Assert.ThrowsAsync<ControlledFailureException>(
            () => service.ReadAsync());

        Assert.Equal(ExitCodes.JiraFailure, exception.ExitCode);
        Assert.Contains("HTTP 401", exception.Message);
        Assert.DoesNotContain("secret-token", exception.Message);
    }

    [Fact]
    public async Task Rejects_malformed_Jira_responses()
    {
        var service = Service(
            new RecordingHandler(_ => Json(HttpStatusCode.OK, "not-json")),
            new JiraConfiguration(),
            Context("PAY-42"));

        var exception = await Assert.ThrowsAsync<ControlledFailureException>(
            () => service.ReadAsync());

        Assert.Equal(ExitCodes.JiraFailure, exception.ExitCode);
        Assert.Contains("invalid response", exception.Message);
    }

    private static JiraContextService Service(
        HttpMessageHandler handler,
        IConfigurationHelper configuration,
        PullRequestContext context)
        => new(
            new TestHttpClientFactory(handler),
            configuration,
            new FakeContextReader<PullRequestContext>(context),
            new JiraIssueKeyDetector(),
            new JiraIssueContextParser(),
            new FakeTextLogger());

    private static PullRequestContext Context(
        string headRef,
        string title = "No issue in title",
        string body = "No issue in body")
        => new("owner/repo", 7, "main", "base-sha", headRef, "head-sha", title, body);

    private static HttpResponseMessage Json(HttpStatusCode statusCode, string body)
        => new(statusCode)
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
        };

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(responseFactory(request));
        }
    }

    private sealed class TestHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient()
            => new(handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
    }

    private sealed class JiraConfiguration : IConfigurationHelper
    {
        public int MaxFindings => 10;
        public string MinSeverity => "low";
        public IReadOnlyList<string> ExcludePaths => [];
        public string? CopilotModel => null;
        public string? CopilotExtraInstructions => null;
        public bool FailOnFindings => false;
        public string JiraUrl => "https://jira.example.com/jira";
        public string JiraProjectKey => "PAY";
        public string JiraAccessToken => "secret-token";
        public bool JiraEnabled => true;
        public string GitHubToken => "github-token";
        public string CopilotToken => "copilot-token";
        public string Repository => "owner/repo";
        public string EventPath => "event.json";
        public string Workspace => Environment.CurrentDirectory;
        public string? StepSummaryPath => null;
    }
}

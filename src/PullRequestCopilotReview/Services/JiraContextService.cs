using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Services;

public sealed class JiraContextService : IContextReader<JiraIssueContext?>
{
    private const string RequestedFields = "summary,description,issuetype,status,priority,labels,components,fixVersions";
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfigurationHelper _configuration;
    private readonly IContextReader<PullRequestContext> _pullRequestContextReader;
    private readonly IJiraIssueKeyDetector _keyDetector;
    private readonly IJiraIssueContextParser _issueParser;
    private readonly ILogger _logger;

    public JiraContextService(
        IHttpClientFactory httpClientFactory,
        IConfigurationHelper configuration,
        IContextReader<PullRequestContext> pullRequestContextReader,
        IJiraIssueKeyDetector keyDetector,
        IJiraIssueContextParser issueParser,
        ILogger logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _pullRequestContextReader = pullRequestContextReader;
        _keyDetector = keyDetector;
        _issueParser = issueParser;
        _logger = logger;
    }

    public async Task<JiraIssueContext?> ReadAsync()
    {
        if (!_configuration.JiraEnabled)
        {
            _logger.Info("Jira context collection is disabled.");
            return null;
        }

        var context = await _pullRequestContextReader.ReadAsync();
        var issueKey = _keyDetector.Detect(context, _configuration.JiraProjectKey!);
        if (issueKey is null)
        {
            _logger.Info($"No {_configuration.JiraProjectKey}-<number> Jira issue key was found in the pull request branch, title, or body; continuing without Jira context.");
            return null;
        }

        var issueUrl = $"{_configuration.JiraUrl}/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}?fields={RequestedFields}";
        using var request = new HttpRequestMessage(HttpMethod.Get, issueUrl);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _configuration.JiraAccessToken);

        try
        {
            using var httpClient = _httpClientFactory.CreateClient();
            using var response = await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead);
            if (!response.IsSuccessStatusCode)
            {
                throw Failure(issueKey, response.StatusCode);
            }

            await using var stream = await response.Content.ReadAsStreamAsync();
            using var document = await JsonDocument.ParseAsync(stream);
            var issue = _issueParser.Parse(document.RootElement, issueKey, _configuration.JiraUrl!);
            _logger.Info($"Collected Jira context for {issue.Key}.");
            return issue;
        }
        catch (ControlledFailureException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw new ControlledFailureException(
                ExitCodes.JiraFailure,
                $"Timed out while retrieving Jira issue {issueKey}.");
        }
        catch (HttpRequestException ex)
        {
            throw new ControlledFailureException(
                ExitCodes.JiraFailure,
                $"Failed to retrieve Jira issue {issueKey}: {ex.Message}",
                ex);
        }
        catch (JsonException ex)
        {
            throw new ControlledFailureException(
                ExitCodes.JiraFailure,
                $"Jira returned an invalid response for issue {issueKey}.",
                ex);
        }
    }

    private static ControlledFailureException Failure(string issueKey, HttpStatusCode statusCode)
        => new(
            ExitCodes.JiraFailure,
            $"Failed to retrieve Jira issue {issueKey}: Jira returned HTTP {(int)statusCode} ({statusCode}).");
}

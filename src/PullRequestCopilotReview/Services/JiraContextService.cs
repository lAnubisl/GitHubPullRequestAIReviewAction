using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Services;

public sealed class JiraContextService : IJiraContextService
{
    private const string RequestedFields = "summary,description,issuetype,status,priority,labels,components,fixVersions";
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfigurationHelper _configuration;
    private readonly IJiraIssueKeyDetector _keyDetector;
    private readonly ILogger _logger;

    public JiraContextService(
        IHttpClientFactory httpClientFactory,
        IConfigurationHelper configuration,
        IJiraIssueKeyDetector keyDetector,
        ILogger logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _keyDetector = keyDetector;
        _logger = logger;
    }

    public async Task<JiraIssueContext?> GetAsync(
        PullRequestContext context,
        CancellationToken cancellationToken = default)
    {
        if (!_configuration.JiraEnabled)
        {
            _logger.Info("Jira context collection is disabled.");
            return null;
        }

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
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw Failure(issueKey, response.StatusCode);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var issue = Parse(document.RootElement, issueKey);
            _logger.Info($"Collected Jira context for {issue.Key}.");
            return issue;
        }
        catch (ControlledFailureException)
        {
            throw;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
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

    private JiraIssueContext Parse(JsonElement root, string requestedKey)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("fields", out var fields)
            || fields.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Jira issue response did not contain a fields object.");
        }

        var key = requestedKey;

        return new JiraIssueContext(
            key,
            $"{_configuration.JiraUrl}/browse/{Uri.EscapeDataString(key)}",
            GetString(fields, "summary"),
            GetText(fields, "description"),
            GetNestedString(fields, "issuetype", "name"),
            GetNestedString(fields, "status", "name"),
            GetNestedString(fields, "priority", "name"),
            GetStringArray(fields, "labels"),
            GetNamedArray(fields, "components"),
            GetNamedArray(fields, "fixVersions"));
    }

    private static ControlledFailureException Failure(string issueKey, HttpStatusCode statusCode)
        => new(
            ExitCodes.JiraFailure,
            $"Failed to retrieve Jira issue {issueKey}: Jira returned HTTP {(int)statusCode} ({statusCode}).");

    private static string GetString(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static string GetText(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return string.Empty;
        }

        return value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : value.GetRawText();
    }

    private static string GetNestedString(JsonElement element, string name, string nestedName)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object
            ? GetString(value, nestedName)
            : string.Empty;

    private static IReadOnlyList<string> GetStringArray(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString() ?? string.Empty)
                .Where(item => item.Length > 0)
                .ToArray()
            : Array.Empty<string>();

    private static IReadOnlyList<string> GetNamedArray(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.Object)
                .Select(item => GetString(item, "name"))
                .Where(item => item.Length > 0)
                .ToArray()
            : Array.Empty<string>();
}

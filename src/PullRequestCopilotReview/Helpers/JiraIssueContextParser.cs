using System.Text.Json;
using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Helpers;

public sealed class JiraIssueContextParser : IJiraIssueContextParser
{
    public JiraIssueContext Parse(JsonElement root, string requestedKey, string jiraUrl)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("fields", out var fields)
            || fields.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Jira issue response did not contain a fields object.");
        }

        return new JiraIssueContext(
            requestedKey,
            $"{jiraUrl}/browse/{Uri.EscapeDataString(requestedKey)}",
            GetString(fields, "summary"),
            GetText(fields, "description"),
            GetNestedString(fields, "issuetype", "name"),
            GetNestedString(fields, "status", "name"),
            GetNestedString(fields, "priority", "name"),
            GetStringArray(fields, "labels"),
            GetNamedArray(fields, "components"),
            GetNamedArray(fields, "fixVersions"));
    }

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

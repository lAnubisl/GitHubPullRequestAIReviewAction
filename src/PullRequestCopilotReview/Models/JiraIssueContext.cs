using System.Text.Json;

namespace PullRequestCopilotReview.Models;

public sealed class JiraIssueContext
{
    public JiraIssueContext(JsonElement jiraIssue, string requestedKey, string jiraUrl)
    {
        if (jiraIssue.ValueKind != JsonValueKind.Object
            || !jiraIssue.TryGetProperty("fields", out var fields)
            || fields.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Jira issue response did not contain a fields object.");
        }

        Key = requestedKey;
        Url = $"{jiraUrl}/browse/{Uri.EscapeDataString(requestedKey)}";
        Summary = GetString(fields, "summary");
        Description = GetText(fields, "description");
        IssueType = GetNestedString(fields, "issuetype", "name");
        Status = GetNestedString(fields, "status", "name");
        Priority = GetNestedString(fields, "priority", "name");
        Labels = GetStringArray(fields, "labels");
        Components = GetNamedArray(fields, "components");
        FixVersions = GetNamedArray(fields, "fixVersions");
    }

    public JiraIssueContext(
        string key,
        string url,
        string summary,
        string description,
        string issueType,
        string status,
        string priority,
        IReadOnlyList<string> labels,
        IReadOnlyList<string> components,
        IReadOnlyList<string> fixVersions)
    {
        Key = key;
        Url = url;
        Summary = summary;
        Description = description;
        IssueType = issueType;
        Status = status;
        Priority = priority;
        Labels = labels;
        Components = components;
        FixVersions = fixVersions;
    }

    public string Key { get; }

    public string Url { get; }

    public string Summary { get; }

    public string Description { get; }

    public string IssueType { get; }

    public string Status { get; }

    public string Priority { get; }

    public IReadOnlyList<string> Labels { get; }

    public IReadOnlyList<string> Components { get; }

    public IReadOnlyList<string> FixVersions { get; }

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

using System.Text.Json;
using System.Text.Json.Serialization;

namespace PullRequestCopilotReview.Models;

internal sealed class PullRequestFileDto
{
    public static IReadOnlyList<PullRequestFileDto> ParseFiles(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        if (root.ValueKind == JsonValueKind.Array
            && root.GetArrayLength() > 0
            && root[0].ValueKind == JsonValueKind.Array)
        {
            return root.EnumerateArray()
                .SelectMany(page => page.Deserialize<PullRequestFileDto[]>(options) ?? Array.Empty<PullRequestFileDto>())
                .ToArray();
        }

        return JsonSerializer.Deserialize<PullRequestFileDto[]>(json, options) ?? Array.Empty<PullRequestFileDto>();
    }

    [JsonPropertyName("filename")]
    public string? FileName { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("additions")]
    public int Additions { get; set; }

    [JsonPropertyName("deletions")]
    public int Deletions { get; set; }

    [JsonPropertyName("patch")]
    public string? Patch { get; set; }
}

namespace PullRequestCopilotReview.Models;

public sealed record PullRequestFile(
    string FileName,
    string Status,
    int Additions,
    int Deletions,
    string? Patch,
    IReadOnlyList<DiffHunk> Hunks)
{
    public static IReadOnlyList<PullRequestFile> ParseFiles(string json)
        => PullRequestFileDto.ParseFiles(json)
            .Select(file =>
            {
                var patch = Truncate(file.Patch, 120_000);
                var hunks = DiffHunk.Parse(patch);
                return new PullRequestFile(
                    file.FileName ?? string.Empty,
                    file.Status ?? "modified",
                    file.Additions,
                    file.Deletions,
                    patch,
                    hunks);
            })
            .ToArray();

    private static string? Truncate(string? value, int maxCharacters)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxCharacters)
        {
            return value;
        }

        return value[..maxCharacters] + "\n[diff truncated]";
    }
}

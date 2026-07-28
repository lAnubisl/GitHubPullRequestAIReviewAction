using PullRequestCopilotReview.Interfaces;

namespace PullRequestCopilotReview.Tests;

internal sealed class FakeSecretMasker : ISecretMasker
{
    public IReadOnlyList<string?> Secrets { get; private set; } = [];

    public void Mask(params string?[] secrets)
    {
        Secrets = secrets;
    }
}

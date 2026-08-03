using PullRequestCopilotReview.Interfaces;

namespace PullRequestCopilotReview.Tests;

internal sealed class FakeSecretMasker : ISecretMasker
{
    public bool WasCalled { get; private set; }

    public void Mask()
    {
        WasCalled = true;
    }
}

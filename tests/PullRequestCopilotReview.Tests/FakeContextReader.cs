using PullRequestCopilotReview.Interfaces;

namespace PullRequestCopilotReview.Tests;

internal sealed class FakeContextReader<TResult>(TResult result) : IContextReader<TResult>
{
    public int Calls { get; private set; }

    public Task<TResult> ReadAsync()
    {
        Calls++;
        return Task.FromResult(result);
    }
}

namespace PullRequestCopilotReview.Interfaces;

public interface IContextReader<TResult>
{
    public Task<TResult> ReadAsync();
}

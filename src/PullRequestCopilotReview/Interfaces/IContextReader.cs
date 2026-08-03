namespace PullRequestCopilotReview.Interfaces;

public interface IContextReader<TResult>
{
    Task<TResult> ReadAsync();
}

public interface IContextReader<TArgument, TResult>
{
    Task<TResult> ReadAsync(TArgument? argument = default);
}

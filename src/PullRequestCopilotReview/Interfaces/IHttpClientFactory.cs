namespace PullRequestCopilotReview.Interfaces;

public interface IHttpClientFactory
{
    HttpClient CreateClient();
}

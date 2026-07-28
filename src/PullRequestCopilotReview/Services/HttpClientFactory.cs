using PullRequestCopilotReview.Interfaces;

namespace PullRequestCopilotReview.Services;

public sealed class HttpClientFactory : IHttpClientFactory, IDisposable
{
    private readonly SocketsHttpHandler _handler;
    private readonly TimeSpan _timeout;
    private bool _disposed;

    public HttpClientFactory(TimeSpan timeout, TimeSpan pooledConnectionLifetime)
    {
        _timeout = timeout;
        _handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = pooledConnectionLifetime
        };
    }

    public HttpClient CreateClient()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new HttpClient(_handler, disposeHandler: false)
        {
            Timeout = _timeout
        };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _handler.Dispose();
        _disposed = true;
    }
}

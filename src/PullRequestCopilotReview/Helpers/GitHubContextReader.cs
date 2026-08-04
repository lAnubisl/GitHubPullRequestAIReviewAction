using System.Text.Json;
using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Helpers;

public sealed class GitHubContextReader : IContextReader<PullRequestContext>
{
    private readonly IConfigurationHelper _configuration;
    private readonly Lazy<Task<PullRequestContext>> _context;
    private readonly ILogger _logger;

    public GitHubContextReader(IConfigurationHelper configuration, ILogger logger)
    {
        _configuration = configuration;
        _logger = logger;
        _context = new Lazy<Task<PullRequestContext>>(ReadCoreAsync);
    }

    public Task<PullRequestContext> ReadAsync()
        => _context.Value;

    private async Task<PullRequestContext> ReadCoreAsync()
    {
        await using var stream = File.OpenRead(_configuration.EventPath);
        using var document = await JsonDocument.ParseAsync(stream);
        var context = PullRequestContext.Parse(_configuration.Repository, document.RootElement);
        _logger.Info($"Reviewing {context.Repository} pull request #{context.PullRequestNumber}.");
        return context;
    }
}

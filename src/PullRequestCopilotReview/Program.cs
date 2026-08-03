using PullRequestCopilotReview;
using PullRequestCopilotReview.Helpers;
using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;
using PullRequestCopilotReview.Services;

ILogger logger = new TextLogger();
IConfigurationHelper configuration;
try
{
    configuration = new ConfigurationHelper();
}
catch (ControlledFailureException ex)
{
    logger.Error(ex.Message);
    Environment.ExitCode = ex.ExitCode;
    return;
}

ICommandRunner commandRunner = new CommandRunner(
    logger,
    line => logger.Info($"[stdout] {line}"),
    line => logger.Info($"[stderr] {line}"));
IDiffParser diffParser = new DiffParser();
IContextReader<PullRequestContext> pullRequestContextReader = new GitHubContextReader(configuration, logger);
IGitHubClient githubClient = new GitHubClient(commandRunner, configuration, diffParser, logger);
using var httpClientFactory = new HttpClientFactory(
    timeout: TimeSpan.FromSeconds(15),
    pooledConnectionLifetime: TimeSpan.FromMinutes(5));
IJiraIssueKeyDetector jiraIssueKeyDetector = new JiraIssueKeyDetector();
IContextReader<string?, JiraIssueContext?> jiraContextReader = new JiraClient(
    httpClientFactory,
    configuration,
    new JiraIssueContextParser(),
    logger);
IPromptBuilder promptBuilder = new PromptBuilder(configuration);
IReviewResponseValidator reviewResponseValidator = new ReviewResponseValidator();
ICopilotSessionEventLogger eventLogger = new CopilotSessionEventLogger(logger);
ICopilotRunner copilotRunner = new CopilotSdkRunner(new GitHubCopilotSdkClient(), configuration, reviewResponseValidator, eventLogger);
IStepSummaryWriter summaryWriter = new StepSummaryWriter(configuration);

IReviewApplication app = new PullRequestReviewApp(
    logger,
    configuration,
    pullRequestContextReader,
    githubClient,
    jiraIssueKeyDetector,
    jiraContextReader,
    promptBuilder,
    copilotRunner,
    summaryWriter,
    new PathFilter(),
    new GitHubSecretMasker(configuration));

Environment.ExitCode = await app.RunAsync();

# Pull Request Copilot Review Action

A composite GitHub Action that reviews pull request changes with the [GitHub Copilot SDK for .NET](https://github.com/github/copilot-sdk/tree/main/dotnet). It validates Copilot's response against the pull request diff, then publishes a summary and inline review comments.

The reviewer operates with read-only Copilot tools. It does not modify files, create commits, push branches, or create pull requests.

## How it works

[![Pull Request Copilot Review Action workflow](docs/assets/pull-request-review-workflow.svg)](docs/assets/pull-request-review-workflow.svg)

## Quick start

```yaml
name: AI Pull Request Review

on:
  pull_request:
    types: [opened, synchronize, reopened]

permissions:
  contents: read
  pull-requests: write

jobs:
  ai-review:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v6
        with:
          fetch-depth: 0

      - uses: your-org/pull-request-copilot-review@v1
        with:
          min_severity: medium
          max_findings: 10
        env:
          GH_TOKEN: ${{ github.token }}
          COPILOT_GITHUB_TOKEN: ${{ secrets.COPILOT_GITHUB_TOKEN }}
```

See the [label-triggered workflow with Jira integration](docs/examples/review-pull-request.yml) for a more complete example.

To run reviews only when a label is added, include the `labeled` pull request activity and guard the job with the label name. The action attempts to remove the triggering label after the review starts so it can be added again later. A label-removal failure is logged as a warning and does not stop the review.

## Inputs

| Input | Default | Description |
| --- | --- | --- |
| `max_findings` | `10` | Maximum number of findings to publish. |
| `min_severity` | `low` | Lowest severity to publish: `low`, `medium`, or `high`. |
| `exclude_paths` | empty | Comma-separated paths or globs to ignore. |
| `copilot_model` | empty | Optional Copilot model name. |
| `copilot_extra_instructions` | empty | Optional reviewer instructions added to the prompt. |
| `fail_on_findings` | `false` | Exit non-zero when qualifying findings are returned. |
| `jira_url` | empty | Jira Server or Data Center base URL, including any context path. |
| `jira_project_key` | empty | Project key used to detect Jira issue keys in pull request metadata. |

## Documentation

- [Configure `GH_TOKEN`](docs/gh-token.md) for GitHub API access and pull request publishing.
- [Configure `COPILOT_GITHUB_TOKEN`](docs/copilot-github-token.md) using the built-in job token or a fine-grained personal access token.
- [Configure `JIRA_ACCESS_TOKEN`](docs/jira-access-token.md) and optional Jira issue context.
- [Copilot review-session and validation contract](docs/copilot-sdk-streaming.md) for streaming, response validation, retries, logging, and the read-only security boundary.
- [Complete workflow example](docs/examples/review-pull-request.yml) for label-triggered reviews with Jira integration.

Repository secrets and write-enabled job tokens are normally unavailable to untrusted fork and Dependabot pull requests. Keep the `pull_request` trigger; do not switch to `pull_request_target` merely to expose credentials. The authentication guides describe the supported alternatives and security implications.

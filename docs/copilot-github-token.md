# Configure `COPILOT_GITHUB_TOKEN`

`COPILOT_GITHUB_TOKEN` authenticates the GitHub Copilot SDK used by this action. The environment variable is required for every review run, including runs that set a custom `copilot_model` input.

The action passes its value directly to the SDK as `CopilotClientOptions.GitHubToken`. It is not used for GitHub API requests, repository checkout, or Jira. `GH_TOKEN` separately authenticates GitHub API operations.

For GitHub API authentication, see [Configure `GH_TOKEN`](gh-token.md).

## Choose an authentication source

The value assigned to `COPILOT_GITHUB_TOKEN` can come from either the workflow's built-in token or a fine-grained personal access token:

| Token source | Recommended when | Copilot usage billed to | Stored secret |
| --- | --- | --- | --- |
| `${{ github.token }}` | Organization automation with Copilot CLI organization billing enabled | Organization | No |
| Fine-grained personal access token | Organization billing is unavailable, or usage should belong to a particular user | Token owner's Copilot entitlement | Yes |

GitHub recommends the built-in token for automation in organization-owned repositories because it is short-lived and does not require secret rotation. See GitHub's explanation of [Copilot CLI authentication and billing in Actions](https://docs.github.com/en/copilot/concepts/agents/copilot-cli/copilot-cli-in-github-actions).

## Option A: use the built-in job token

For an organization-owned repository, an organization owner must enable **Copilot CLI** and **Allow use of Copilot CLI billed to the organization** under the organization's Copilot policies. The workflow must also grant `copilot-requests: write`.

Map the built-in token to both environment-variable names required by this action:

```yaml
permissions:
  contents: read
  pull-requests: write
  copilot-requests: write

steps:
  - uses: actions/checkout@v6
    with:
      fetch-depth: 0

  - name: Review pull request
    uses: your-org/pull-request-copilot-review@v1
    env:
      GH_TOKEN: ${{ github.token }}
      COPILOT_GITHUB_TOKEN: ${{ github.token }}
```

Although the values are identical in this configuration, the action still passes them explicitly to separate consumers: `GH_TOKEN` goes to GitHub CLI API commands and `COPILOT_GITHUB_TOKEN` goes to the Copilot SDK.

If the organization policy is unavailable or the Copilot request is rejected, use a fine-grained personal access token instead. See GitHub's guide to [using Copilot CLI in Actions with `GITHUB_TOKEN`](https://docs.github.com/en/copilot/how-tos/copilot-cli/use-copilot-cli-in-actions).

## Option B: use a fine-grained personal access token

Use this option when Copilot usage should be attributed to a user's Copilot entitlement or organization-billed authentication is unavailable.

### Prerequisites

The GitHub account that owns the token must:

- have an active GitHub Copilot entitlement;
- be allowed to use Copilot CLI by any applicable organization or enterprise policy; and
- own the token personally. The required permission is not available on organization-owned tokens.

### 1. Create the token

1. Open [GitHub's new fine-grained personal access token page](https://github.com/settings/personal-access-tokens/new).
2. Enter a descriptive name, such as `Pull request Copilot review`, and set an expiration date that follows your credential policy.
3. For **Resource owner**, select your personal account, not an organization.
4. Under **Repository access**, choose the smallest option appropriate for the account. This action does not use the Copilot token to read repository contents or call repository APIs.
5. Under **Permissions**, open **Account permissions**, add **Copilot Requests**, and set it to **Read-only**.
6. Generate the token and copy it immediately. Fine-grained tokens start with `github_pat_`.

Do not use a classic personal access token beginning with `ghp_`; Copilot does not support classic tokens. See GitHub's [Copilot CLI authentication requirements](https://docs.github.com/en/copilot/reference/copilot-cli-reference/cli-command-reference#environment-variables).

### 2. Store the token as an Actions secret

1. Open the repository that runs the action on GitHub.
2. Go to **Settings** > **Secrets and variables** > **Actions**.
3. Select **New repository secret**.
4. Set the name to `COPILOT_GITHUB_TOKEN`.
5. Paste the fine-grained token and select **Add secret**.

Use an organization Actions secret instead if the same token must be shared across approved repositories. Restrict the secret's repository access and rotate the token before it expires.

### 3. Pass the secret to the action

```yaml
permissions:
  contents: read
  pull-requests: write

steps:
  - uses: actions/checkout@v6
    with:
      fetch-depth: 0

  - name: Review pull request
    uses: your-org/pull-request-copilot-review@v1
    env:
      GH_TOKEN: ${{ github.token }}
      COPILOT_GITHUB_TOKEN: ${{ secrets.COPILOT_GITHUB_TOKEN }}
```

The secret name on the right may be different, but the environment variable on the left must be `COPILOT_GITHUB_TOKEN`:

```yaml
COPILOT_GITHUB_TOKEN: ${{ secrets.MY_COPILOT_PAT }}
```

Do not put the token directly in the workflow file, an Actions variable, an action input, or repository source code.

## Keep authentication scopes explicit

When using a personal token for Copilot, use independently scoped credentials:

| Environment variable | Used by | Recommended value |
| --- | --- | --- |
| `GH_TOKEN` | GitHub CLI API calls that read and comment on the pull request | `${{ github.token }}` |
| `COPILOT_GITHUB_TOKEN` | GitHub Copilot SDK requests | Fine-grained PAT with **Copilot Requests: Read-only** |

The action masks both values in its logs and does not automatically substitute one variable for the other.

## Pull requests from forks and Dependabot

GitHub does not pass repository or organization secrets to `pull_request` workflows from forks and normally downgrades the built-in token's write permissions. Dependabot pull requests have the same restrictions. Under the default security settings, the action therefore cannot both authenticate as configured and publish its review for these pull requests.

Do not use `pull_request_target` merely to expose credentials to untrusted pull request code. Use a trusted maintainer-controlled workflow or another explicitly reviewed process if external contributions must be reviewed. See GitHub's documentation on [fork pull request workflows](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows#workflows-in-forked-repositories).

## Troubleshooting

- **`COPILOT_GITHUB_TOKEN is required`**: confirm that the value is mapped in the action step's `env` block. For the PAT option, also confirm the secret exists and is available to the repository.
- **Built-in token is rejected**: confirm `copilot-requests: write` is present and the organization permits Copilot CLI usage billed to the organization.
- **Authentication failure or HTTP 401 with a PAT**: check whether the token expired or was revoked, and confirm it is a fine-grained token owned by the personal account with Copilot access.
- **HTTP 403 or policy denial with a PAT**: confirm **Copilot Requests: Read-only** is enabled and that organization or enterprise policy permits the account to use Copilot CLI.

GitHub's [Copilot CLI authentication troubleshooting guide](https://docs.github.com/en/copilot/how-tos/copilot-cli/set-up-copilot-cli/troubleshoot-copilot-cli-auth) covers token, account, entitlement, and policy failures in more detail.

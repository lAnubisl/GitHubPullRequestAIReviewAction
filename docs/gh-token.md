# Configure `GH_TOKEN`

`GH_TOKEN` authenticates the GitHub CLI API requests made by this action. It is required for every review run and is used to:

- read the pull request's changed files and patches;
- publish inline review comments;
- publish the review summary as a pull request comment; and
- remove the triggering label after a label-triggered review starts.

The action does not use `GH_TOKEN` to check out code, push branches, create commits, or create pull requests. It does not pass this token to the Copilot SDK or Jira.

For Copilot authentication, see [Configure `COPILOT_GITHUB_TOKEN`](copilot-github-token.md).

## Recommended: use the built-in job token

GitHub automatically creates a short-lived `GITHUB_TOKEN` for every workflow job. You do not need to create or store it as a repository secret. Pass it to the action under the required `GH_TOKEN` environment-variable name:

```yaml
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

These permissions are sufficient for the action:

- `contents: read` allows `actions/checkout` to read the repository; and
- `pull-requests: write` allows the action to read changed files, publish inline and summary comments, and remove a label from the pull request.

The environment variable on the left must be named `GH_TOKEN`. `${{ github.token }}` and `${{ secrets.GITHUB_TOKEN }}` both expose the built-in job token; the context form above makes it clear that no user-created secret is required.

See GitHub's documentation on [using `GITHUB_TOKEN` in workflows](https://docs.github.com/en/actions/how-tos/security-for-github-actions/security-guides/automatic-token-authentication), [pull request review comments](https://docs.github.com/en/rest/pulls/comments), and [pull request labels](https://docs.github.com/en/rest/issues/labels).

## Alternative: use a fine-grained personal access token

Use a fine-grained personal access token (PAT) when organization policy restricts the built-in job token or the review must run under a specific user identity.

### 1. Create the token

1. Open [GitHub's new fine-grained personal access token page](https://github.com/settings/personal-access-tokens/new).
2. Enter a descriptive name, such as `Pull request review action`, and choose an expiration date.
3. Select the owner of the repository under **Resource owner**.
4. Under **Repository access**, select only the repository that runs the action when possible.
5. Under **Repository permissions**, grant **Pull requests: Read and write**.
6. Generate the token and copy it immediately.

The token owner must already have sufficient repository access. An organization may require approval before a fine-grained PAT can access its resources.

### 2. Store the token as a repository secret

In the repository that runs the action, go to **Settings** > **Secrets and variables** > **Actions** > **New repository secret**. Name the secret `GH_TOKEN`, paste the token, and select **Add secret**.

### 3. Pass the secret to the action

The workflow `permissions` block scopes only the built-in job token; it does not limit a PAT. Keep `contents: read` for checkout and pass the PAT only to the review action:

```yaml
permissions:
  contents: read

steps:
  - uses: actions/checkout@v6
    with:
      fetch-depth: 0

  - uses: your-org/pull-request-copilot-review@v1
    env:
      GH_TOKEN: ${{ secrets.GH_TOKEN }}
      COPILOT_GITHUB_TOKEN: ${{ secrets.COPILOT_GITHUB_TOKEN }}
```

Do not put the token directly in the workflow file, an Actions variable, an action input, or repository source code.

## Alternative: use a GitHub App installation token

A GitHub App is preferable to a user-owned PAT for centrally managed organization automation. Install an app on the repository with **Pull requests: Read and write**, then generate its short-lived installation token earlier in the job:

```yaml
- name: Create GitHub App token
  id: app-token
  uses: actions/create-github-app-token@v3
  with:
    app-id: ${{ vars.APP_ID }}
    private-key: ${{ secrets.APP_PRIVATE_KEY }}

- name: Review pull request
  uses: your-org/pull-request-copilot-review@v1
  env:
    GH_TOKEN: ${{ steps.app-token.outputs.token }}
    COPILOT_GITHUB_TOKEN: ${{ secrets.COPILOT_GITHUB_TOKEN }}
```

Store the app's private key as an Actions secret; do not store generated installation tokens because they are short-lived. See GitHub's guide to [making authenticated requests with a GitHub App in Actions](https://docs.github.com/en/apps/creating-github-apps/authenticating-with-a-github-app/making-authenticated-api-requests-with-a-github-app-in-a-github-actions-workflow).

## Pull requests from forks and Dependabot

For `pull_request` workflows from forks, GitHub does not pass repository secrets and normally downgrades the built-in `GITHUB_TOKEN` to read-only. Dependabot pull requests receive the same treatment. Consequently, this action cannot authenticate to Copilot or publish its review in those runs under the default security settings.

Do not switch to `pull_request_target` merely to expose secrets to untrusted pull request code. Keep the `pull_request` trigger and use a trusted maintainer-controlled workflow or another explicitly reviewed process if external contributions must be reviewed. See GitHub's documentation on [fork pull request workflows](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows#workflows-in-forked-repositories).

## Choosing a token

| Token source | Recommended when | Stored repository secret |
| --- | --- | --- |
| `${{ github.token }}` | Default for same-repository pull requests | No |
| Fine-grained PAT | Built-in-token policy is too restrictive or a user identity is required | Yes |
| GitHub App installation token | Organization automation should not depend on a person's account | Only the app private key |

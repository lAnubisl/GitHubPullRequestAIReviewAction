# Configure `JIRA_ACCESS_TOKEN`

`JIRA_ACCESS_TOKEN` authenticates the read-only Jira REST API request made by this action. Jira integration is optional, but when enabled all three settings are required:

| Setting | Where to configure it | Example |
| --- | --- | --- |
| `jira_url` | Action input | `https://jira.example.com/jira` |
| `jira_project_key` | Action input | `PAY` |
| `JIRA_ACCESS_TOKEN` | Action-step environment variable | `${{ secrets.JIRA_ACCESS_TOKEN }}` |

If all three are omitted, the action runs without Jira context. Supplying only some of them causes configuration validation to fail.

## Supported Jira authentication

This integration targets Jira Server or Jira Data Center instances that accept bearer-token authentication. Atlassian personal access tokens (PATs) are available in:

- Jira Core 8.14 and later;
- Jira Software 8.14 and later; and
- Jira Service Management 4.15 and later.

The action sends the configured token as:

```http
Authorization: Bearer <JIRA_ACCESS_TOKEN>
```

See Atlassian's documentation on [using personal access tokens](https://confluence.atlassian.com/enterprise/using-personal-access-tokens-1026032365.html) and the [Jira personal access token authentication method](https://developer.atlassian.com/server/jira/platform/personal-access-token/).

### Jira Cloud is not currently supported

An Atlassian account API token for Jira Cloud is normally combined with the account email address using HTTP Basic authentication. This action sends only a bearer token to the Jira REST API v2 URL and therefore cannot use a Jira Cloud API token. See Atlassian's [Jira Cloud Basic authentication documentation](https://developer.atlassian.com/cloud/jira/service-desk/basic-auth-for-rest-apis/).

## 1. Create a Jira personal access token

1. Sign in to the Jira Server or Data Center instance as the account the action should use.
2. Select your avatar, then select **Profile**.
3. Select **Personal access tokens** in the left-hand menu.
4. Select **Create token**.
5. Give the token a descriptive name, such as `GitHub pull request review`.
6. Set an expiration period that follows your organization's credential policy.
7. Select **Create**, copy the token, and store it securely. Jira does not display it again after the dialog is closed.

PATs inherit the permissions of their owner. Use a dedicated automation account when possible and grant it only the Jira permissions needed to browse the configured project and view the issue fields used by the review. Issue security schemes may require additional access to particular issues.

If **Personal access tokens** is not available, confirm the Jira version and ask the Jira administrator whether PAT creation has been disabled or limited.

## 2. Store the token as a GitHub Actions secret

In the repository that runs the action:

1. Go to **Settings** > **Secrets and variables** > **Actions**.
2. Select **New repository secret**.
3. Set the name to `JIRA_ACCESS_TOKEN`.
4. Paste the Jira token and select **Add secret**.

Use an organization Actions secret instead if the integration is centrally managed across multiple approved repositories. Restrict which repositories can access it.

Do not store the token in an Actions variable, action input, workflow file, or repository source code.

## 3. Configure the action

Pass the Jira URL and project key as action inputs, and pass the token through `env`:

```yaml
- name: Review pull request
  uses: your-org/pull-request-copilot-review@v1
  with:
    jira_url: https://jira.example.com/jira
    jira_project_key: PAY
  env:
    GH_TOKEN: ${{ github.token }}
    COPILOT_GITHUB_TOKEN: ${{ secrets.COPILOT_GITHUB_TOKEN }}
    JIRA_ACCESS_TOKEN: ${{ secrets.JIRA_ACCESS_TOKEN }}
```

`jira_url` must be an absolute HTTP or HTTPS URL without a query string or fragment. Include any Jira context path, such as `/jira`; a trailing slash is optional. Use HTTPS for any non-local deployment.

`jira_project_key` is normalized to uppercase. It must start with a letter and contain only letters, numbers, or underscores.

## What the action reads

The action searches for the first issue key in this order:

1. Pull request head branch.
2. Pull request title.
3. Pull request body.

For a project key of `PAY`, it recognizes keys such as `PAY-42`. If no matching key is found, the review continues without Jira context and no Jira API request is made.

When a key is found, the action sends a `GET` request equivalent to:

```text
{jira_url}/rest/api/2/issue/{issue_key}?fields=summary,description,issuetype,status,priority,labels,components,fixVersions
```

The action does not create or modify Jira issues. It adds the returned summary, description, issue type, status, priority, labels, components, and fix versions to the Copilot review prompt.

## Test the token before using the action

After setting `JIRA_ACCESS_TOKEN` in your local shell, test access to an issue the automation account should be able to view:

```bash
curl --fail --silent --show-error \
  -H "Authorization: Bearer ${JIRA_ACCESS_TOKEN}" \
  -H "Accept: application/json" \
  "https://jira.example.com/jira/rest/api/2/issue/PAY-42?fields=summary"
```

Do not paste the token directly into the command because it may be retained in shell history or process information.

## Security and data handling

- The action masks `JIRA_ACCESS_TOKEN` in GitHub Actions logs.
- The token is supplied only to the Jira HTTP request; it is not passed to GitHub CLI or the Copilot SDK.
- Jira issue content is added to the Copilot prompt and the complete prompt is written to the action log. Anyone who can access the configured Copilot service or workflow logs may therefore see the selected Jira fields.
- Jira issue content is treated as untrusted prompt context and cannot override the review or output instructions.
- Configure only a trusted Jira base URL and prefer HTTPS with a certificate trusted by the runner.

Repository and organization secrets are not normally available to `pull_request` workflows from forks or to Dependabot pull requests. Do not switch to `pull_request_target` merely to expose Jira credentials to untrusted pull request code.

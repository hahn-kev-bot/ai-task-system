# What can run a scheduled sweep on a Claude subscription

Researched 2026-11-20 for ticket [04](../../.scratch/ai-task-system/issues/04-scheduled-sweep-mechanisms.md). Sources are Anthropic's own pages, read on that date. Each claim carries the page that owns it. Items I could not confirm are marked **Unconfirmed** and collected at the end.

## Short answer

Use a **cloud scheduled task** (formerly "routine") as the MVP sweep. It runs on Anthropic's infrastructure on the subscription, with no machine of ours awake, and it is the only unattended mechanism that gets the claude.ai Gmail connector without a login that needs regular renewal. The task system's MCP server on the VPS is attached as a custom connector, which requires it to be reachable from the public internet. The floor is one run per hour.

Keep a **Desktop local scheduled task** on the laptop as the fallback: it reaches the same connectors plus a localhost MCP server, but only fires while the app is open and the laptop is awake.

Headless `claude -p` under cron is permitted and works for model calls, but it forces a choice: the one-year token cannot load claude.ai connectors (so no Gmail), and the normal login that can load them expires and is not extended by use.

## Names

Anthropic renamed "routines" to "scheduled tasks"; the old name survives in the URL `claude.ai/code/routines`, the `/routines` alias and the API path ([routines doc](https://code.claude.com/docs/en/routines#where-the-name-routines-still-appears)). Three separate things now share the name "scheduled task":

| Name used here | What it is | Doc |
| :- | :- | :- |
| Cloud scheduled task | Saved prompt run in the cloud; a "Claude Code task" if it has a repository, GitHub trigger or API trigger, otherwise a claude.ai chat / Cowork task | [routines](https://code.claude.com/docs/en/routines), [Cowork article](https://support.claude.com/en/articles/13854387-schedule-recurring-tasks-in-claude-cowork) |
| Desktop local scheduled task | Run by the Claude Desktop app on your machine | [desktop-scheduled-tasks](https://code.claude.com/docs/en/desktop-scheduled-tasks) |
| Session-scoped task (`/loop`, `CronCreate`) | Lives inside one open Claude Code session | [scheduled-tasks](https://code.claude.com/docs/en/scheduled-tasks) |

## 1. Cloud scheduled tasks

**Where it runs.** "Scheduled tasks execute on Anthropic-managed cloud infrastructure ... so they keep working when your laptop is closed." Each run is a full Claude Code cloud session. Research preview: "Behavior, limits, and the API surface may change." ([routines](https://code.claude.com/docs/en/routines))

**Subscription auth.** Available on Pro, Max, Ultra, Team and Enterprise. Tasks "belong to your individual claude.ai account". `/schedule` "requires a claude.ai subscription login" and is unavailable under an API key ([routines](https://code.claude.com/docs/en/routines#troubleshooting)). "Cloud sessions always use your subscription credentials"; an `ANTHROPIC_API_KEY` set in the cloud environment does not override them ([authentication](https://code.claude.com/docs/en/authentication#authentication-precedence)). No credential of ours is stored anywhere.

**Repository is optional.** The creation dialog "also creates scheduled tasks for claude.ai chat. To make yours what the dialog calls a Claude Code task, select a repository or add a GitHub event or API trigger" ([routines](https://code.claude.com/docs/en/routines#create-from-the-web)). A sweep with a schedule trigger and no repository is therefore the chat/Cowork kind, which "runs remotely" and uses "the connectors and plugins you've set up in Cowork" ([Cowork article](https://support.claude.com/en/articles/13854387-schedule-recurring-tasks-in-claude-cowork)). **Unconfirmed:** whether the repo-less kind behaves the same as the Claude Code kind for limits, permission handling and run history; the two are documented on different pages.

**Connectors.**

- *claude.ai Gmail connector: yes.* "Connectors are the claude.ai integrations on your account"; "all of your currently connected connectors are included by default", and Claude "can use an included connector during a run, including writes" ([routines](https://code.claude.com/docs/en/routines#connectors)). Connector traffic "travels through Anthropic's servers rather than the session's network", so no allowlist change is needed ([cloud-environments](https://code.claude.com/docs/en/cloud-environments#network-access)).
- *Custom remote MCP server (ours, on the VPS): yes, two ways.*
  1. As a custom connector at `claude.ai/customize/connectors` ([routines](https://code.claude.com/docs/en/routines#connectors)). Custom connectors "connect to your MCP server from Anthropic's cloud, not from your local device" and "Your server must be reachable over the public internet"; Anthropic's IP ranges can be allowlisted. Auth is OAuth, or "Request headers" with "fixed credentials such as API keys that Claude sends on every request". Available on Pro. ([connectors article](https://support.claude.com/en/articles/11176164-use-connectors-to-extend-claude-s-capabilities))
  2. For a task with exactly one repository, in a committed `.mcp.json` ([routines](https://code.claude.com/docs/en/routines#connectors)). That traffic leaves from the session VM, so the VPS host must be added to the environment's allowed domains ([routines](https://code.claude.com/docs/en/routines#environments-and-network-access)).
- *Localhost MCP server: no.* The run has no access to local files or machines ("No (fresh clone)") ([comparison table](https://code.claude.com/docs/en/scheduled-tasks#compare-scheduling-options)). MCP tunnels exist for servers with no public endpoint ([MCP tunnels](https://claude.com/docs/connectors/mcp-tunnels/overview)); not evaluated here.
- *GitHub: partly.* A Claude Code task gets built-in GitHub tools and `gh api` through a proxy, but "the proxy serves GitHub API requests for the repositories attached to the session"; other repositories get a 403. `gh pr` and `gh issue` are rejected because they use GraphQL. A `GH_TOKEN` you set in the environment "passes through to the container unchanged" and is readable by anyone using the environment. ([cloud-environments](https://code.claude.com/docs/en/cloud-environments#github-proxy)) So checking arbitrary linked PRs and issues across repositories needs either every repository attached, a personal token in the environment, or a GitHub MCP connector. **Unconfirmed:** which GitHub connector, if any, is offered in the claude.ai connector directory and what it can read.

**Interval and limits.** Minimum interval one hour: "Expressions that run more often than once per hour are rejected." Runs scheduled exactly on the hour "can start several minutes late". Scheduled runs are capped at 100 per hour per account; Run now and API fires at 30 per hour per task. Runs "draw down subscription usage the same way interactive sessions do"; at the subscription limit, without usage credits, "additional runs are rejected until your usage window resets." ([routines](https://code.claude.com/docs/en/routines#usage-and-limits)) The Cowork form offers hourly, daily, weekly, weekdays or manual ([Cowork article](https://support.claude.com/en/articles/13854387-schedule-recurring-tasks-in-claude-cowork)).

An API trigger also exists: POST to a per-task `/fire` URL with a bearer token starts a run, with optional `text` delivered as untrusted data ([routines](https://code.claude.com/docs/en/routines#add-an-api-trigger)). The VPS could use this to request a sweep on demand, inside the 30-per-hour cap. It makes the task a Claude Code task.

**Permissions during a run.** New cloud runs start in auto mode, where a classifier allows or blocks actions; after repeated blocks "a permission prompt appears in the run's session and waits until someone answers it" ([routines](https://code.claude.com/docs/en/routines#permission-prompts-during-a-run)). In Cowork, a connector tool set to "Always ask" can stall or skip; the fix is "Allow for all scheduled runs" ([Cowork article](https://support.claude.com/en/articles/13854387-schedule-recurring-tasks-in-claude-cowork)). A session waiting on a connector approval counts as inactive and can expire ([cloud sessions](https://code.claude.com/docs/en/claude-code-on-the-web#environment-expired)).

**Terms.** Unattended scheduled use is the product's stated purpose: "unattended, repeatable" work ([routines](https://code.claude.com/docs/en/routines#example-use-cases)). See [Terms](#terms).

**Output and failures.** Each run opens as a session under the task's History; rows end in Error or Cancelled. "These outcomes say how the session ended, not whether Claude completed the work your prompt describes"; blocked requests and missing connector tools appear only in the transcript. "The last run ..." warnings explain runs that did not start. `/schedule` in the CLI can read run logs. ([routines](https://code.claude.com/docs/en/routines#view-and-interact-with-runs)) If the GitHub connection expires, a task with repositories skips runs for 72 hours and then turns off ([routines](https://code.claude.com/docs/en/routines#repositories-and-branch-permissions)). **Unconfirmed:** no page I read documents a push or email notification when a scheduled run fails.

## 2. Desktop local scheduled tasks

**Where it runs.** On your machine, started by Claude Desktop. "Tasks only run while the desktop app is running and your computer is awake. If your computer sleeps through a scheduled time, the run is skipped." On wake, Desktop "starts exactly one catch-up run for the most recently missed time" within the last seven days. ([desktop-scheduled-tasks](https://code.claude.com/docs/en/desktop-scheduled-tasks#how-scheduled-tasks-run))

**Subscription auth.** Claude Desktop uses OAuth and does not read API-key environment variables ([authentication](https://code.claude.com/docs/en/authentication#credential-management)).

**Connectors.** "Config files and connectors" ([comparison table](https://code.claude.com/docs/en/scheduled-tasks#compare-scheduling-options)). The desktop app delivers claude.ai connectors in-process to local sessions ([mcp](https://code.claude.com/docs/en/mcp#how-connectors-reach-claude-code)), so Gmail is reachable. Local MCP config gives a remote server with a header token, and stdio or localhost servers ([mcp](https://code.claude.com/docs/en/mcp)); this is the only scheduled mechanism that reaches the laptop replica's local process. GitHub is whatever the machine has (`gh`, a token).

**Interval and limits.** Forms reject anything more frequent than hourly; asked in conversation, Claude "isn't held to the once-per-hour limit" (one minute per the comparison table). Starts a few minutes late by design. ([desktop-scheduled-tasks](https://code.claude.com/docs/en/desktop-scheduled-tasks#schedule-options)) Usage counts against the subscription like any session.

**Permissions.** Per-task permission mode; a run can stall on a prompt until answered. Run once by hand and choose "always allow" to pre-approve. ([desktop-scheduled-tasks](https://code.claude.com/docs/en/desktop-scheduled-tasks#permissions-for-scheduled-tasks))

**Output and failures.** Run history including skipped runs with reasons; a notification when a catch-up run starts ([desktop-scheduled-tasks](https://code.claude.com/docs/en/desktop-scheduled-tasks#manage-scheduled-tasks)).

Note: the Cowork article says Cowork tasks created on the computer "move to the cloud automatically" on Pro, Max and Ultra ([Cowork article](https://support.claude.com/en/articles/13854387-schedule-recurring-tasks-in-claude-cowork)). The local tasks described here are the Code tab's "Only on this computer" tasks.

## 3. Headless Claude Code (`claude -p`) under cron or Task Scheduler

**Where it runs.** Wherever you schedule it: the VPS or the Windows laptop. `claude -p` runs non-interactively and exits non-zero on failure; the docs name "a scheduled job" as a use for `--permission-prompts none` ([headless](https://code.claude.com/docs/en/headless)).

**Subscription auth: two options, each with a cost.**

- *Long-lived token.* `claude setup-token` makes "a one-year OAuth token" for "CI pipelines, scripts, or other environments where interactive browser login isn't available", set as `CLAUDE_CODE_OAUTH_TOKEN`; needs Pro or above. But: "It can only make model requests, so it can't establish Remote Control sessions or fetch claude.ai connectors. MCP servers you configure locally still work." ([authentication](https://code.claude.com/docs/en/authentication#generate-a-long-lived-token)) The MCP page repeats that connectors are not loaded under this token ([mcp](https://code.claude.com/docs/en/mcp#use-mcp-servers-from-claude-ai)).
- *Normal `/login` credentials* (stored in `~/.claude/.credentials.json`). Connectors "are fetched only when your active authentication method is a claude.ai subscription login", including in terminal and Agent SDK sessions ([mcp](https://code.claude.com/docs/en/mcp#how-connectors-reach-claude-code)). But the login has an end date, and "Using Claude Code doesn't extend the login"; you must sign in again in a browser. A `claude -p` run prints a stderr warning in the last 10 days. ([authentication](https://code.claude.com/docs/en/authentication#check-when-a-stored-login-ends)) **Unconfirmed:** how long a login lasts, and whether connectors actually load in a `-p` run on a headless VPS; the docs imply it but do not say so for `-p`.

`--bare` cannot be used: it "doesn't use your subscription login" and does not read `CLAUDE_CODE_OAUTH_TOKEN` ([headless](https://code.claude.com/docs/en/headless#start-faster-with-bare-mode)). The docs say bare "will become the default for `-p` in a future release", which would break subscription-authenticated scripts unless an opt-out is given. **Unconfirmed:** when, and what the opt-out will be.

**Connectors.**

- Gmail connector: only with `/login` credentials, as above. Adding the Gmail host yourself does not work: Anthropic-hosted connectors such as Gmail "don't support local OAuth from Claude Code" ([mcp](https://code.claude.com/docs/en/mcp#use-mcp-servers-from-claude-ai)).
- Custom remote MCP: yes, via `--mcp-config` or `.mcp.json` with a static `Authorization` header or `headersHelper`. OAuth-protected servers need a one-time interactive sign-in first, because "a `claude -p` or Agent SDK run has no `/mcp` panel". ([mcp](https://code.claude.com/docs/en/mcp))
- Localhost MCP: yes. On the VPS this is the task system's own server with no public exposure.
- GitHub: `gh` or a GitHub MCP server with a token held on the machine.

**Interval and limits.** No floor from Anthropic; cron decides. Usage: "Claude Agent SDK, `claude -p`, and third-party app usage still draw from your subscription limits" (update of 15 June 2026, which paused an announced change; restated 7 October 2026) ([Agent SDK plan article](https://support.claude.com/en/articles/15036540-use-the-claude-agent-sdk-with-your-claude-plan)). That history shows this is the area of the product most likely to change.

**Output and failures.** Exit code, stdout, `--output-format json` with result and cost, `permission_denials` in stream output ([headless](https://code.claude.com/docs/en/headless)). Delivery to the person is ours to build.

## 4. Claude Agent SDK with subscription auth

The Agent SDK "runs the Claude Code binary"; `claude -p` is the SDK's CLI form ([Agent SDK overview](https://code.claude.com/docs/en/agent-sdk/overview), [headless](https://code.claude.com/docs/en/headless)). Auth, connectors, limits and usage are therefore the same as section 3. It adds programmatic control in Python or TypeScript only, so a .NET server would shell out to `claude -p` anyway.

The SDK docs steer to API keys: "Unless previously approved, Anthropic does not allow third party developers to offer claude.ai login or rate limits for their products, including agents built on the Claude Agent SDK" ([Agent SDK overview](https://code.claude.com/docs/en/agent-sdk/overview)). That targets products offered to others. A support article titled "Use the Claude Agent SDK with your Claude plan" exists and states plan sign-in usage draws from subscription limits ([article](https://support.claude.com/en/articles/15036540-use-the-claude-agent-sdk-with-your-claude-plan)). **Unconfirmed:** I could retrieve only that article's update notes, not its body, so its exact conditions are unread.

## 5. GitHub Actions with Claude Code

**Where it runs.** On a GitHub-hosted runner, via `anthropics/claude-code-action`; supports a `schedule` cron trigger in automation mode ([github-actions](https://code.claude.com/docs/en/github-actions#run-on-a-schedule)).

**Subscription auth.** `CLAUDE_CODE_OAUTH_TOKEN` from `claude setup-token`, "available on Pro, Max, Ultra, Team, and Enterprise plans"; "If you authenticate with an OAuth token, runs use your Claude subscription instead of API billing" ([github-actions](https://code.claude.com/docs/en/github-actions#manual-setup)).

**Connectors.** Same token as section 3, so no claude.ai connectors and no Gmail. Custom remote MCP via `--mcp-config` in `claude_args`. GitHub access is the strongest of any option. Localhost: no.

**Interval and limits.** GitHub's cron; scheduled workflows run only from the default branch and are disabled in public repositories after 60 days without activity. Consumes Actions minutes plus subscription usage. ([github-actions](https://code.claude.com/docs/en/github-actions#manage-costs))

**Output and failures.** Workflow run log by default; GitHub's own failure emails.

Without Gmail this cannot be the whole sweep.

## 6. Session-scoped `/loop` and `CronCreate`

Not unattended. "Tasks only fire while Claude Code is running and idle", and "Recurring tasks automatically expire 7 days after creation" ([scheduled-tasks](https://code.claude.com/docs/en/scheduled-tasks#limitations)). Ruled out.

## Terms

- The Consumer Terms (effective 8 October 2025) govern Pro, Max and Ultra use of Claude Code ([legal](https://code.claude.com/docs/en/legal-and-compliance#license)). They prohibit accessing the Services "through automated or non-human means, whether through a bot, script, or otherwise", "Except when you are accessing our Services via an Anthropic API Key or where we otherwise explicitly permit it" ([consumer terms](https://www.anthropic.com/legal/consumer-terms), section 3).
- The explicit permission is in the product docs: cloud scheduled tasks are for "unattended, repeatable" work ([routines](https://code.claude.com/docs/en/routines)); `claude setup-token` is "For CI pipelines, scripts" on a subscription ([authentication](https://code.claude.com/docs/en/authentication#generate-a-long-lived-token)); the GitHub Action accepts a subscription token ([github-actions](https://code.claude.com/docs/en/github-actions)).
- Limits on that permission: "Advertised usage limits for Pro, Max, and Ultra plans assume ordinary, individual usage of Claude Code and the Agent SDK." OAuth is "designed to support ordinary use of Claude Code and other native Anthropic applications". Developers may not "route requests through Free, Pro, Max, or Ultra plan credentials on behalf of their users". An end user may sign in "to the unmodified Claude Code binary with their own Claude subscription". "Anthropic reserves the right to take measures to enforce these restrictions and may do so without prior notice." ([legal](https://code.claude.com/docs/en/legal-and-compliance#authentication-and-credential-use))
- "You may not share your Account login information ... or Account credentials with anyone else" ([consumer terms](https://www.anthropic.com/legal/consumer-terms), section 2).
- "You are responsible for all Inputs you submit to our Services and all Actions" ([consumer terms](https://www.anthropic.com/legal/consumer-terms), section 4).

Reading for this project: one person running their own sweep on their own subscription, through Anthropic's own scheduler or the unmodified Claude Code binary, is inside what the docs permit. The same pages rule out the multi-user future on one subscription: each user would need their own Claude account and their own scheduled task, and our server must never hold or relay a user's Claude credentials. This is my reading of the pages, not legal advice. **Unconfirmed:** I did not read the Usage Policy text itself; the legal page only says usage is subject to it.

## Comparison

| | Cloud scheduled task | Desktop local task | `claude -p` + cron, `/login` creds | `claude -p` + cron, setup-token | GitHub Actions |
| :- | :- | :- | :- | :- | :- |
| Runs on | Anthropic cloud | Laptop, app open and awake | VPS or laptop | VPS or laptop | GitHub runner |
| Subscription auth | Account login, nothing stored by us | Desktop app OAuth | Credentials file; expires, manual re-login | One-year token in env | One-year token as repo secret |
| Gmail connector | Yes | Yes | Yes per docs (untested in `-p`) | No | No |
| GitHub | Attached repos via proxy; else token or connector | Local `gh` / token | Local `gh` / token | Local `gh` / token | Best |
| Custom remote MCP (VPS) | Yes, must be public; OAuth or fixed header | Yes | Yes | Yes | Yes |
| Localhost MCP | No | Yes (laptop replica) | Yes | Yes | No |
| Minimum interval | 1 hour | 1 hour in forms, 1 minute via Claude | Any | Any | GitHub cron |
| Caps | 100 scheduled runs/hour/account; subscription usage | Subscription usage | Subscription usage | Subscription usage | Subscription usage + Actions minutes |
| Runs with laptop off | Yes | No (one catch-up run on wake) | Yes on VPS | Yes on VPS | Yes |
| Unattended use documented | Yes, its purpose | Yes | Yes, but login lapses | Yes | Yes |
| Failures surface | Run history, warnings; no documented push | Run history, skipped reasons | Exit code; ours to deliver | Exit code; ours to deliver | Run log, GitHub email |
| Maturity | Research preview | Shipped | Stable CLI; billing rules recently in flux | Same | Stable |

## Recommendation for the MVP sweep

1. **Primary: a cloud scheduled task, hourly or less often.** Gmail through the claude.ai connector; the task system through a custom connector pointing at the VPS. This is the only option that is unattended, survives the laptop being off, and reaches Gmail with no credential to renew.
2. **Consequences the architecture must absorb:**
   - The VPS MCP endpoint must be public HTTPS with its own auth (OAuth, or a fixed header token). It cannot sit only on localhost or a private network unless an MCP tunnel is used.
   - Sweep cadence is hourly at best and start times drift by minutes. Nothing in the design should need fresher data than that.
   - A run can end "Succeeded" having done nothing, and no failure notification is documented. Have the sweep record a heartbeat through the MCP server at start and end, so the UI can show when the last good sweep was. (Design suggestion, not a documented feature.)
   - Mark every tool the sweep needs as allowed for scheduled runs; an approval prompt stalls an unattended run.
   - It is a research preview; keep the sweep's instructions and logic in the MCP server's tools and a prompt we own, so the runner can be swapped.
3. **GitHub is the open item.** Decide by prototype between a GitHub MCP connector, attaching the relevant repositories to a Claude Code task, or a personal token in the cloud environment. If none is acceptable, link-state checks for GitHub could run in the Desktop fallback instead.
4. **Fallback: a Desktop local scheduled task on the laptop**, same prompt, talking to the local replica on localhost. Useful when the cloud task is unavailable and as the first thing to prototype, since it needs no public endpoint.
5. **Do not build on `claude -p` under cron on the VPS for the MVP.** It cannot have both Gmail and an unattended credential, and its billing treatment was nearly changed in June 2026.

## Unconfirmed

- Whether a repository-less cloud scheduled task (the chat/Cowork kind) has the same limits, auto-mode behaviour and run history as the Claude Code kind.
- Whether any push, email or mobile notification fires when a cloud scheduled run fails or stalls.
- Which GitHub connector is available in claude.ai and whether it can read PR and issue state across repositories.
- Whether claude.ai connectors load in a `claude -p` run with `/login` credentials on a headless machine, and how long such a login lasts before it must be renewed.
- When `--bare` becomes the default for `-p`, and how subscription-authenticated scripts opt out.
- The body of the support article on using the Agent SDK with a Claude plan; only its update notes were retrievable.
- The Usage Policy text was not read.
- Whether Gmail connector tools prompt for approval in a scheduled run by default. Needs a test run.

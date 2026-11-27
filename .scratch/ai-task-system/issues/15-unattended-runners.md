# Prove the unattended runner on the laptop

Type: task
Status: resolved
Blocked by: none

## Question

The design rests on one unattended Claude session on the laptop, doing both triage and the sweep, and it has not been run. Create a Claude Desktop local scheduled task that, in one run, reads Gmail through the account connector, reads GitHub issues and pull requests across several repositories, and calls an MCP server from the local Claude Code config. Record:

1. Whether one run reaches all three.
2. Whether it runs with no one answering prompts, once permissions are pre-approved.
3. Whether it runs while the app is in the background, and what happens to runs missed while the laptop sleeps.
4. What a failure looks like and whether anything tells the person.

HITL: the person creates the Desktop task. The answer records each result.

Running Claude on the VPS was dropped from this ticket on 2026-11-20: the person deferred it as a later plan.

## Progress

2026-11-20: the remote stub had been taken down, so the MCP server under test is the same stub in a new local mode: `connector-stub` in Claude Code user config, started by Claude over stdio from `spikes/connector-stub/publish`, writing notes to `spikes/connector-stub/data`. No daemon and no sign-in.

A headless dry run of the task prompt (`claude -p` from the laptop) reached all three in one run with no permission prompt: Gmail returned 23 threads, `gh` returned 8 pull requests and 214 issues from two repositories, and both stub tools worked. This shows the laptop's Claude Code config can do the job; it does not yet show that a Desktop scheduled task does. The prompt is in [spikes/desktop-task/PROMPT.md](../../../spikes/desktop-task/PROMPT.md).

## Answer

Resolved 2026-11-23 on an assumption, not a result. The person chose to assume the Desktop scheduled task works and to start building. No Desktop run was recorded in the stub's notes.

What is known: a headless Claude Code run on the laptop reached Gmail, GitHub through `gh`, and a local MCP server in one run with no permission prompt. What is not known: whether a Desktop scheduled task behaves the same, runs in the background, catches up after sleep, or reports failure. Check these when the sweep is first set up; if it fails, the fallback is a headless `claude -p` run from Windows Task Scheduler, which needs a fresh login about every nine days.

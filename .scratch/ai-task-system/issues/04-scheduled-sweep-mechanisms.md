# What can run a scheduled Claude session on a subscription

Type: research
Status: resolved
Blocked by: none

## Question

Which mechanisms can run an unattended, scheduled Claude session on a subscription with no API key (scheduled cloud agents or routines, headless Claude Code on a VPS or laptop, others)? For each: which connectors it can reach (Gmail, GitHub, a custom MCP server), frequency and usage limits, where it runs, and what the terms allow.

## Answer

Resolved 2026-11-20. Findings: [docs/research/scheduled-sweep-mechanisms.md](../../../docs/research/scheduled-sweep-mechanisms.md).

Use a **cloud scheduled task** (formerly "routine") for the MVP sweep. It runs on Anthropic's cloud on the subscription, needs no machine of ours, and reaches the claude.ai Gmail connector. The task system's MCP server is attached as a custom connector, so the VPS endpoint must be public HTTPS with OAuth or a fixed header token. Minimum interval is one hour; 100 scheduled runs per hour per account; runs draw on subscription usage. It is a research preview.

Fallback: a **Desktop local scheduled task** on the laptop. Same connectors plus localhost MCP, but only while the app is open and the laptop awake.

Rejected for MVP: `claude -p` under cron and GitHub Actions. The one-year `setup-token` cannot load claude.ai connectors (no Gmail); the normal login can, but expires and needs manual renewal. `/loop` is not unattended.

Terms: one person's own unattended use through Anthropic's scheduler or the unmodified binary is documented as permitted. Routing several users through one subscription is not.

Open: GitHub access across repositories from a cloud run, and failure notification (none documented). Both need a prototype run.

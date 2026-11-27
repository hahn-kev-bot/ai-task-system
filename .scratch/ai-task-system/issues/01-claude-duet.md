# What Claude Duet is and how it could drive proactive work

Type: research
Status: resolved
Blocked by: none

## Question

What is Claude Duet, what can it do on a Claude subscription, and which of its capabilities could make the task system more proactive than a scheduled sweep? State what it can reach (custom MCP connectors, Gmail, GitHub), what triggers it, and its limits.

## Answer

Claude Duet is a real Anthropic product: a proactive agent in its own iOS, Android and web app, in research preview since October 2026 for US Pro, Max and Ultra subscribers by waitlist. It runs on a cloud computer, uses the account's connectors, memory and skills, and shares the plan's usage limits.

Triggers: a user message, a morning brief, and background checks of connected accounts "every few hours". It is a poller with push notifications. No webhook or API trigger is documented.

Reach: Gmail is confirmed. GitHub and custom remote MCP connectors are not mentioned on any Duet page. Connected apps "carry over", and a third-party project uses a custom connector from Duet, but whether background checks call custom connectors is unknown. Sends, payments, signatures and deletions wait for approval.

Fit: treat Duet as an optional extra client of the task system's MCP server, useful for phone capture and a morning brief. Do not build the sweep on it. Claude Code scheduled tasks (formerly routines) are the better proactive mechanism: our own prompt, hourly schedule, GitHub event triggers, and an HTTP endpoint the server could call.

Two checks on a real Duet account would close the unknowns. Findings: [docs/research/claude-duet.md](../../../docs/research/claude-duet.md)

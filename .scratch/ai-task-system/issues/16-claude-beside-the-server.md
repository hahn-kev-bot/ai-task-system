# Let a Claude session beside the server use its tools

Type: task
Status: resolved
Blocked by: none

## Question

A Claude Code session now runs on the VPS, in its own container, on the same Team login the laptop uses. The person reaches it from the phone. Can it edit the board, so that tasks can be talked about from the phone and triaged while the laptop is off, without a third replica and without an account-level connector?

## Answer

2026-12-22, decided with the person. Yes: the server serves Claude's tools itself.

- With `AITASKS_MCP_KEY` set, server mode serves the same tools as the laptop at `/mcp`, on a second port (`AITASKS_MCP_PORT`, 8081 by default). The key goes in an `Authorization: Bearer` header. Without the key the server is as before.
- This is the one exception to "the server trusts nothing without an Access token". Access cannot vouch for a caller on the Docker network, because its requests never pass through Cloudflare. The exception is held to that port: it serves `/mcp` and nothing else, and every other port answers `/mcp` with 404, so the tunnel cannot reach the tools.
- The deployment puts the port on a private Docker network that only the server and Claude's container join. The key is the second lock, for anything else that ever lands on that network.
- A second copy in Claude's container was rejected: a third replica to run and back up, for no gain while the server is on the same machine.
- Changes made this way are commits on the server's replica, attributed to Claude (or to triage or the sweep by the `X-AiTasks-Actor` header), and reach the laptop at its next sync.

This changes two fixed inputs on the map: Claude no longer runs only on the laptop, and "running Claude on the VPS" is no longer out of scope. Whether triage and the sweep move to the VPS session is not decided here; a scheduled wake of that session is being tested first.

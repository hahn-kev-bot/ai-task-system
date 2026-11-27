# Prove the connector path end to end

Type: task
Status: resolved
Blocked by: none

## Question

The research left facts that only a real run can settle, and the topology and the sweep both rest on them. Stand up a throwaway MCP server on the VPS (public HTTPS, OAuth 2.1 as described in [How the Claude phone app reaches a self-hosted connector](02-phone-access.md), one trivial read tool and one trivial write tool), add it as a custom connector, and record what happens in each case:

1. The Claude phone app can call it.
2. A cloud scheduled task can have it attached and call it unattended. One user report says custom connectors could not be attached.
3. The same scheduled run can read Gmail and can read GitHub issues and pull requests across several repositories, not only an attached one.
4. A failed run tells the person somehow.
5. Claude Duet can call it, in a chat and from a background check, and whether a write needs approval.

HITL: the person adds the connector, signs in, and runs the phone and Duet checks. The answer records each result and the stub's location.

## Progress

2026-11-20: stub built at [spikes/connector-stub](../../../spikes/connector-stub/README.md) (.NET 10, MCP C# SDK 2.4.0, stateless Streamable HTTP, OAuth 2.1 in the same process). Verified locally with curl; Docker image not yet built. The VPS is reached only through a Cloudflare tunnel, so the check also records whether Cloudflare's bot or WAF rules block Anthropic's servers. Waiting on the person to deploy and run the five checks in the README.

2026-11-20, later: deployed at `https://mcp-test.<domain>/mcp` behind the Cloudflare tunnel.

- Claude Code works. Added with `claude mcp add --transport http --scope user connector-stub …`, signed in with `claude mcp login`, and a headless run called `stub_write` and `stub_read`. The server saw user `kevin`, user agent `claude-code/2.1.329`, and no `clientInfo`. Calls came from the laptop's own IP, so this says nothing yet about Cloudflare and Anthropic's cloud.
- Claude Code used the code grant from a `Bun` user agent. Its first MCP request in this SDK version is `server/discover`, not `initialize`.
- Blocked: the person's Claude account is a Team account and they cannot add a custom connector. Checks 1 to 5 all need an account-level connector, so none has run.

## Answer

Resolved 2026-11-20. The account-level connector path is not available to this person, so the design moves off it. None of the five checks ran.

- The Claude account is a Team plan (`claude auth status`). On Team only an Owner can add a custom connector, and the person has ruled out both asking an Owner and a second personal subscription.
- Without an account-level connector there is no way for the phone app, a cloud scheduled task or Claude Duet to reach the task system. Those five questions stay unanswered and no longer matter to the design.
- What was proven: a .NET 10 MCP server (C# SDK 2.4.0, stateless Streamable HTTP) with OAuth 2.1 in the same process works behind the Cloudflare tunnel, and Claude Code signs in to it and calls its tools. Claude Code sends no `clientInfo`, and its first request is `server/discover`.
- Claude Code's own login on this account expires about every nine days (`loginExpiresAt`), which matters for any unattended runner.

Decisions the person made in place of the connector path:

- The phone does not talk to Claude about tasks. Capture from the phone goes through the viewing UI on the VPS, as raw text into an inbox.
- Triage of the inbox runs in Claude on the VPS. (Later the same day the person deferred Claude on the VPS; triage runs on the laptop.)
- Anything needing Gmail or other account connectors, including the sweep, runs in Claude on the laptop.

The stub is at [spikes/connector-stub](../../../spikes/connector-stub/README.md), deployed at `https://mcp-test.<domain>/mcp`, and registered in Claude Code user config as `connector-stub`. It can be taken down unless [Prove the unattended runner on the laptop](15-unattended-runners.md) reuses it.

# How the Claude phone app reaches a self-hosted connector

Type: research
Status: resolved
Blocked by: none

## Question

Can a self-hosted remote MCP server be used as a custom connector from the Claude phone app, claude.ai and Claude Code on a personal subscription? State the transport and auth the connector must implement, how a user identity reaches the server, and any plan or platform limits.

## Answer

Yes, per Anthropic's docs. Findings: [docs/research/phone-access.md](../../../docs/research/phone-access.md).

- **Plans**: custom connectors work on Free (one only), Pro, Max, Team and Enterprise. Add it once on web or desktop; it is then available on mobile and in Claude Code under a subscription login.
- **Transport**: Streamable HTTP at a public HTTPS URL on port 443, with a public IPv4 `A` record. Claude calls from Anthropic's cloud (`160.79.104.0/21`, `153.61.208.0/20`), never from the phone. A VPN-only host will not work.
- **Auth**: OAuth 2.1 with PKCE S256, protected resource metadata, a `401` challenge, refresh tokens, and CIMD or DCR for client registration. Redirect URI `https://claude.ai/api/mcp/auth_callback`, plus loopback for Claude Code. Authless is allowed but unsafe here; static headers are a limited beta.
- **Identity**: Claude sends no account identity. The server runs its own sign-in and reads the user from the token it issued, so several users means several server accounts.
- **Claude Code** also reaches `http://localhost` servers directly.
- **Limits**: about 150,000 characters per tool result and 240 seconds per call in the hosted apps.

Unconfirmed: mobile use was not tested by hand, and two support pages omit mobile from the custom-connector list.

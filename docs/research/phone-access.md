# Phone access: a self-hosted remote MCP server as a Claude custom connector

Researched 2026-11-20 for ticket [02-phone-access](../../.scratch/ai-task-system/issues/02-phone-access.md). Every claim cites the page that owns it. Nothing here was tested by hand; section 10 lists what the sources leave open.

Source keys used below:

- [S-add] Anthropic docs, "Add a connector that isn't in the directory": https://claude.com/docs/connectors/custom/remote-mcp
- [S-support] Anthropic support, "Get started with custom connectors using remote MCP": https://support.claude.com/en/articles/11175166-get-started-with-custom-connectors-using-remote-mcp
- [S-use] Anthropic support, "Use connectors to extend Claude's capabilities": https://support.claude.com/en/articles/11176164-use-connectors-to-extend-claude-s-capabilities
- [S-start] Anthropic docs, "Get started with connectors": https://claude.com/docs/connectors/getting-started
- [S-build] Anthropic docs, "Build an MCP server for Claude": https://claude.com/docs/connectors/building
- [S-auth] Anthropic docs, "Authentication for connectors": https://claude.com/docs/connectors/building/authentication.md
- [S-lazy] Anthropic docs, "Lazy authentication for MCP servers": https://claude.com/docs/connectors/building/lazy-authentication.md
- [S-test] Anthropic docs, "Test your connector": https://claude.com/docs/connectors/building/testing.md
- [S-trouble] Anthropic docs, "Troubleshoot your connector": https://claude.com/docs/connectors/building/troubleshooting.md
- [S-ip] Anthropic docs, "IP addresses": https://platform.claude.com/docs/en/api/ip-addresses
- [S-cc] Claude Code docs, "Connect Claude Code to tools via MCP": https://code.claude.com/docs/en/mcp
- [S-ccq] Claude Code docs, "Connect to MCP servers" (quickstart): https://code.claude.com/docs/en/mcp-quickstart
- [M-transport] MCP specification 2025-11-25, Transports: https://modelcontextprotocol.io/specification/2025-11-25/basic/transports
- [M-authz] MCP specification 2025-11-25, Authorization: https://modelcontextprotocol.io/specification/2025-11-25/basic/authorization

## 1. Short answer

Yes. A remote MCP server on a public HTTPS host can be added once as a custom connector on a personal plan and then used from claude.ai, the desktop app, the mobile apps and Claude Code. The server should speak Streamable HTTP and act as an OAuth 2.1 resource server, with an authorization server that supports PKCE S256 and either Client ID Metadata Documents or Dynamic Client Registration. The user's identity reaches the server only through the access token that the server's own authorization server issued at sign-in. Claude does not pass a claude.ai account identity.

## 2. Plans

- Custom connectors by URL work on "Free, Pro, Max, Ultra, Team, and Enterprise plans". [S-add] [S-support]
- "On the Free plan, you can add one custom connector." [S-add]
- On Free, Pro, Max and Ultra the user adds the connector to their own account under Customize > Connectors > Add > Add custom connector. [S-add]
- On Team and Enterprise only an Owner (or an Enterprise role that manages libraries) adds it for the organization; each member then connects with their own account. [S-add]

Consequence for "several users later": separate people on personal plans each add the same URL to their own account and sign in themselves. No Anthropic review is involved for a custom connector ("a user or an organization Owner adds it by entering its URL, with no review by Anthropic"). [S-build]

## 3. Mobile

- "A connected connector is available in your conversations on the web, desktop, and mobile." [S-start]
- "Claude mobile app: remote connectors". [S-start]
- "Claude connects to your server from claude.ai, Claude Desktop, Claude mobile, Cowork, and Claude Code, and the same connector infrastructure backs all of them." [S-build]
- Once connected on web or desktop, a service "will be available to use the next time you log in" on Claude for iOS or Android. [S-use]
- Adding from the phone: "Installing connectors on mobile is currently in beta—Claude Desktop and web remain the primary path for custom connectors." [S-use] The add-connector steps in [S-add] describe only web and desktop.
- Connectors are toggled per conversation from the + menu > Connectors. [S-add] [S-start]
- MCP Apps (interactive UI) are listed for claude.ai on the web; the mobile entry lists remote connectors only. [S-start]

One wrinkle: [S-use] and [S-support] say custom connectors "are available on Claude, Cowork, and Claude Desktop" without naming mobile, while [S-start] and [S-build] include mobile for remote connectors generally and [S-support] says the cloud-connection rule holds "across every Claude client, including claude.ai, Claude Desktop, Cowork, and the mobile apps". The reading that fits all pages: add on web or desktop, use on mobile. See section 10.

## 4. Transport

- "Use Streamable HTTP, which the MCP specification defines for remote servers. Claude also supports the legacy HTTP+SSE transport, which is being deprecated in favor of Streamable HTTP." [S-build]
- In the add dialog, "A URL ending in `/sse` selects the older SSE transport." [S-add] Avoid that suffix.
- Claude Code: "HTTP servers are the recommended option"; "The SSE (Server-Sent Events) transport is deprecated." [S-cc]
- Spec requirements for Streamable HTTP [M-transport]:
  - One MCP endpoint path that supports POST and GET (GET may answer 405 if the server offers no server-initiated stream).
  - Each client message is a POST; the server replies with `application/json` or `text/event-stream`.
  - Sessions are optional: the server MAY issue `MCP-Session-Id` at initialize. A stateless server is allowed.
  - Clients send `MCP-Protocol-Version` on later requests; an unsupported value gets 400.
  - Servers MUST validate `Origin` when present and answer 403 if invalid; local servers SHOULD bind to 127.0.0.1 only.
- An overly strict `Origin` check is a known cause of Claude's initialize timing out. [S-test]
- Claude supports tools, prompts and resources, with text and image tool results. It does not support resource subscriptions, sampling, or "advanced or draft capabilities". [S-build]

## 5. Authentication

### What Claude accepts

Three ways in [S-auth]:

| Type | What it is | Availability |
| - | - | - |
| OAuth 2.0 with CIMD (`oauth_cimd`) | Claude identifies itself with a Client ID Metadata Document Anthropic hosts | Supported by default |
| OAuth 2.0 with DCR (`oauth_dcr`) | Claude registers itself via RFC 7591 | Supported by default |
| User-supplied OAuth client | Client ID (and optional secret) typed into the add dialog | Available in the custom connector dialog [S-add] |
| Static request header (`static_headers`) | API key or bearer token stored by Claude and sent on every request | "Beta, for a limited set of organizations" |
| None (`none`) | Authless: "the server accepts requests from anyone who has its URL" | Supported by default |

The add dialog maps to these: Authentication = "Sign in now", "Sign in when needed" (lazy auth) or "No sign-in"; OAuth client = "Use Claude's published identity" (CIMD, recommended), "Register automatically" (DCR), or "Use your own OAuth client". [S-add]

Authless is allowed but unsuitable here: anyone who learns the URL can read and edit tasks, and the server cannot tell users apart. A static header is one shared credential and "don't use it to identify which user is calling" [S-auth]; the request-headers section is also not visible to every account [S-add]. Tokens in the URL query string are prohibited by the spec [M-authz] and advised against by Anthropic [S-auth].

Authentication settings cannot be edited after the connector is added; changing them means removing and re-adding it. [S-add]

### OAuth requirements on the server side

Claude follows the 2025-03-26, 2025-06-18 and 2025-11-25 MCP authorization specifications. [S-build]

MCP server (resource server):

- Answer unauthenticated requests with HTTP `401` and `WWW-Authenticate: Bearer resource_metadata="…"`. "The `401` status is required, because Claude doesn't honor a `WWW-Authenticate` header on a `200` response." [S-auth] A `200` tool result with `isError` does not start sign-in. [S-lazy]
- Serve RFC 9728 protected resource metadata. `resource` must equal the MCP URL exactly as typed into Claude, including the path; `authorization_servers` lists the issuer, and Claude uses only the first entry. [S-auth] The spec makes this metadata a MUST. [M-authz]
- Validate every token: issued for this server (audience), signature, issuer, expiry. Claude sends the RFC 8707 `resource` parameter set to the canonical MCP URL (lowercase scheme and host, no trailing slash). [S-trouble] [M-authz]
- Expect `Authorization: Bearer <token>` on every HTTP request. [M-authz]
- Do not redirect the MCP URL to another host: Claude drops the `Authorization` header on the redirect. [S-trouble]

Authorization server (can be the same .NET app or a separate identity provider on another host [S-auth]):

- Serve RFC 8414 metadata or OpenID Connect discovery at `/.well-known/`. [S-auth] [M-authz]
- Support PKCE with S256 and advertise `"code_challenge_methods_supported": ["S256"]`. Claude sends S256 on every authorization request. [S-auth]
- Give Claude a client identity one of three ways [S-auth]:
  - CIMD: advertise both `"client_id_metadata_document_supported": true` and `"none"` in `token_endpoint_auth_methods_supported`. Claude is then a public client; the server fetches the `client_id` URL and validates `redirect_uri` against the document.
  - DCR: expose a `registration_endpoint`. "DCR causes Claude to register a new client on every fresh connection", so registrations pile up.
  - A pre-registered client the user enters in the dialog.
- Accept these redirect URIs [S-auth]:
  - Hosted apps (claude.ai web, Desktop, mobile, Cowork): exactly `https://claude.ai/api/mcp/auth_callback`.
  - Claude Code, when it signs in to the server directly: loopback `http://localhost:<port>/callback` and `http://127.0.0.1:<port>/callback`, matched with the port ignored. Claude Code's CIMD is at https://claude.ai/oauth/claude-code-client-metadata.
- Token endpoint accepts `application/x-www-form-urlencoded`; the DCR endpoint takes `application/json`. [S-auth]
- Issue refresh tokens and rotate them for public clients. Claude refreshes on a `401` and "proactively up to five minutes before the stored expiry". It adds `offline_access` to the requested scopes if the authorization server lists it. Return `invalid_grant` for a dead refresh token. [S-auth]
- Respond fast: Claude allows 10 seconds for discovery, registration and token endpoints, 30 seconds for refresh. [S-auth]
- The `client_credentials` grant (no user) is not supported. [S-auth]
- Claude caches discovery metadata per server URL for about five minutes. [S-lazy]

MCP spec position: authorization is OPTIONAL; when used over HTTP it is OAuth 2.1; clients and servers SHOULD support CIMD and MAY support DCR, which is "included for backwards compatibility". [M-authz]

## 6. How the server learns which user is calling

- With OAuth, "each user signs in to your service with their own account when they connect". [S-auth] The sign-in happens at the server's own authorization server, which issues the token. The server then identifies the caller from that token (its subject claim, or via RFC 7662 introspection). [S-lazy] [M-authz]
- The access token arrives on every request, so identity is per request and needs no session state. [M-authz]
- `clientInfo` in the MCP handshake names the client (`claude-ai`, `Anthropic`, `claude-code`) but "it's also unauthenticated: any client can claim any name, so it must never feed an authorization decision." [S-test]
- A static header is "the organization's credential, not a person's". [S-auth]
- None of the pages above describe Claude sending a claude.ai user id, email or organization id to a custom connector. The one identity-assertion mechanism documented is Enterprise Managed Auth, which is for Team and Enterprise organizations. [S-auth] [S-use]

Consequence: the server needs its own user accounts and a login page (or a delegated identity provider). Multi-user support is then a matter of one account per person; each person's Claude holds a token bound to their account. For a single user, the login page can be minimal, but the OAuth flow itself is still required for Claude to obtain a token.

## 7. Network requirements

- "Claude connects to your remote MCP server from Anthropic's cloud infrastructure, rather than from your local device." This holds for the mobile apps too. [S-support]
- The server "must be reachable over the public internet from Anthropic's IP ranges" and "on the standard HTTPS port (443)"; URLs with another port are not supported. [S-support]
- The MCP server URL is an HTTPS address, for example `https://mcp.example.com/mcp`. [S-add]
- The hostname must have a public `A` record and every resolved address must be globally routable. "Connectors are IPv4-only". Private, CGNAT, loopback and link-local addresses are rejected before any request is sent. [S-trouble]
- Anthropic's outbound ranges are `160.79.104.0/21` and `153.61.208.0/20`, described as stable addresses "for outbound requests (for example, when making MCP tool calls to external servers)". [S-ip] [S-auth] cites `160.79.104.0/21`. A firewall on the VPS can restrict the MCP and OAuth machine endpoints to these ranges.
- The authorization server's discovery and token endpoints are called from the same ranges. [S-auth] The `/authorize` page is opened by the user's browser, so it must be reachable from the user's own network.
- A WAF, CDN or bot rule returning 403 or 429 to Anthropic breaks the connection. [S-trouble]
- A phone and laptop on a VPN-only or tailnet-only host will not work for the hosted apps: "Servers hosted on a private corporate network, behind a VPN, or blocked by a firewall won't connect." [S-support] Anthropic documents "MCP tunnels" for private-network servers at https://claude.com/docs/connectors/mcp-tunnels/overview (linked from [S-add]; not read for this ticket).

## 8. Claude Code

Two routes to the VPS server, plus the localhost replica:

1. Through the claude.ai connector. "The connectors you add in claude.ai are available in Claude Code, in the terminal and in cloud sessions, when you sign in with your Claude account." [S-start] They are fetched only when the active authentication is a claude.ai subscription login, not an API key. [S-cc] This matches the project's subscription-only constraint.
2. Directly: `claude mcp add --transport http <name> https://host/mcp`, then `/mcp` or `claude mcp login <name>` for the browser OAuth flow. Claude Code supports CIMD and DCR, or `--client-id` / `--client-secret` / `--callback-port` for a pre-registered client, or `--header "Authorization: Bearer …"` for a static token. [S-cc]
   - A server added in Claude Code takes precedence over a claude.ai connector with the same URL; the connector is then listed as hidden. [S-cc]
3. Localhost replica: "Claude Code connects to a `localhost` server directly", with `claude mcp add --transport http authtest http://localhost:3000/mcp` as Anthropic's own example. [S-lazy] No public URL, TLS or OAuth is needed for that route unless the local server demands it; a stdio server is also possible. [S-ccq] The spec says a local HTTP server SHOULD bind to 127.0.0.1 and MUST validate `Origin`. [M-transport]

Scopes: `--scope user` makes a server available in all projects; the default `local` scope is per project. [S-cc]

The hosted apps cannot reach a localhost server: "Claude reaches custom connectors from Anthropic's infrastructure, so `localhost` isn't reachable directly." [S-lazy]

## 9. Known limits

| Limit | claude.ai, Desktop (and the shared hosted infrastructure) | Claude Code |
| - | - | - |
| Tool result size | about 150,000 characters [S-build] | 25,000 tokens by default, set with `MAX_MCP_OUTPUT_TOKENS`; text over 50,000 characters is saved to a file unless the tool declares `anthropic/maxResultSizeChars` (ceiling 500,000) [S-build] [S-cc] |
| Tool call timeout | 240 seconds per call [S-build] | `MCP_TOOL_TIMEOUT` or per-server `timeout`; idle window defaults to five minutes for HTTP servers [S-cc] |
| OAuth endpoint latency | 10 s (discovery, registration, token), 30 s (refresh) [S-auth] | not stated |
| Tool count | none documented | "Claude Code doesn't impose a fixed per-server tool cap; the practical limit is your context window budget." Tool search defers definitions by default. [S-cc] |
| Tool name length | none documented | full name `mcp__<server>__<tool>` over 128 characters is dropped [S-cc] |
| Descriptions | none documented | server instructions and upfront tool descriptions: 4,096 characters; search-loaded tool descriptions: 16,384 [S-cc] |
| Startup | not stated | 30-second default, `MCP_TIMEOUT` [S-ccq] |
| Custom connectors on Free | one [S-add] | n/a |
| Request headers | up to four, header names approved by Anthropic [S-add] | n/a |

Other behaviour worth designing for:

- Claude may ask the user to approve each tool call; per-tool permissions are "Always allow", "Needs approval" or "Blocked". [S-start]
- Unsupported features: sampling, resource subscriptions. [S-build] Anything that needs the server to call the model is out, which fits the fixed input that the server holds no model access.

## 10. Unconfirmed or untested

- Custom connector on mobile, end to end. The docs say connected remote connectors are available on mobile, but two support pages omit mobile from the custom-connector surface list and call mobile install a beta. Not tested by hand. A five-minute check with any public authless MCP server would settle it.
- Whether a custom connector can be added from the phone app itself. Sources point to web or desktop as the path.
- Whether the Request headers section appears for a personal Pro or Max account. Documented as a beta "available to a limited set of organizations".
- The URL of the CIMD Claude uses for the hosted apps. Only Claude Code's is published on the pages read. A server that validates CIMD strictly needs to accept whatever `client_id` URL Claude presents and check `redirect_uri` against the fetched document.
- That Claude sends no claude.ai account identity to the server. This is inferred from the absence of any such mechanism in the docs outside Enterprise Managed Auth, not from an explicit statement.
- Tool count limits and voice-mode behaviour with connectors in the hosted and mobile apps. Nothing found.
- The MCP spec revision to target. Findings cite 2025-11-25, the newest revision Anthropic's connector docs name. The Claude Code docs mention a later protocol revision (2026-07-28) in passing; it was not read.
- .NET library support for Streamable HTTP and the OAuth resource-server and authorization-server roles. Out of this ticket's scope.

# Connector stub

Throwaway server for the ticket [Prove the connector path end to end](../../.scratch/ai-task-system/issues/14-connector-path-check.md). It is an MCP server with two tools (`stub_read`, `stub_write`) and a minimal OAuth sign-in, in one container. Delete it when the ticket is resolved.

Every OAuth step and every MCP call is logged to stdout and to `/data/calls.jsonl`, with the caller's IP, user agent and the client's self-reported name. `stub_read` returns the last 25 log lines, so each check below can be read back from any Claude client.

## Deploy

1. Copy this folder to the VPS.
2. Create `.env` beside `compose.yaml`:

   ```
   PUBLIC_URL=https://<hostname you will give the tunnel>
   STUB_PASSWORD=<a long random password>
   SIGNING_KEY=<64 random characters, e.g. from: openssl rand -hex 32>
   ```

   `PUBLIC_URL` has no trailing slash and no path. `ACCESS_TOKEN_MINUTES` defaults to 15, kept short on purpose so an unattended run has to refresh its token.
3. Pick how the tunnel reaches the container (see the comments in `compose.yaml`), then `docker compose up -d --build`.
4. In Cloudflare Zero Trust, add a public hostname on the tunnel pointing at the service. Leave Cloudflare Access off for this hostname: Claude cannot pass an Access login.
5. Check from any machine:

   ```
   curl -i -X POST https://<hostname>/mcp -d '{}'
   ```

   Expect `401` with a `WWW-Authenticate: Bearer resource_metadata=...` header. A Cloudflare challenge page, `403` or `429` here means a WAF or bot rule is in the way.

## Add the connector

On claude.ai (web): Settings → Connectors → Add custom connector. URL `https://<hostname>/mcp`. Keep the default OAuth client option. Sign in on the stub's page with any name and the password.

If Claude reports it cannot connect while the curl check passes, Cloudflare is probably blocking Anthropic's servers. Add a WAF custom rule that skips bot and managed rules for source IPs in `160.79.104.0/21` and `153.61.208.0/20`, and note that this was needed.

## The checks

For each, ask Claude to call `stub_write` with a note naming the situation, then `stub_read`.

1. **Phone app**: in a chat on the Claude phone app.
2. **Cloud scheduled task**: create one with the connector attached, prompt "call stub_write with 'scheduled run' and the current time, then stub_read". Let it run at least twice, more than 15 minutes apart, so the second run has to refresh its token.
3. **Gmail and GitHub in the same scheduled run**: extend the prompt to list three recent Gmail subjects and to list open issues or pull requests from two repositories that are not attached to the task, and write what it could reach into a note.
4. **Failure notice**: `docker compose stop`, let a scheduled run fire, and see whether anything tells you. Then `docker compose start`.
5. **Claude Duet**: in a Duet chat; note whether the write asked for approval. Then ask Duet to include the stub in its background checks and look later for a call you did not start.

Read the results with `docker compose logs connector-stub` or by asking any Claude client to call `stub_read`.

## Tested so far

Locally, with curl, on 2026-11-20: the 401 challenge, both metadata documents, client registration, the sign-in page, the code and refresh grants with PKCE, and both tools. The Docker image has not been built: Docker was not running on the laptop.

# Deploying the VPS replica

The VPS runs the same program as the laptop, in server mode. It holds a full copy of the tasks, serves the UI to the phone, and answers the laptop's sync calls. It has no sign-in page: Cloudflare Access signs people in, and the server verifies the token Access attaches to every request.

Nothing reaches the server without a valid Access token for this application. Keep the container off public ports; only the tunnel should reach it.

## 1. Cloudflare

1. **Tunnel**: add a public hostname, for example `tasks.<your domain>`, pointing at the container (step 2 says which address).
2. **Access application**: create a self-hosted application for that hostname. Add two policies:
   - Action **Allow**, including your email address.
   - Action **Service Auth**, including the service token from the next step. Without this action Access shows the laptop a login page instead of letting it through.
3. **Service token**: create one (Access controls → Service credentials → Service tokens). Copy the Client ID and Client Secret now; the secret is shown once. This is how the laptop gets past Access.
4. **AUD tag**: copy the application's audience tag (Applications → the application → Edit → Additional settings).

## 2. VPS

The VPS needs no source code: CI publishes the image to `ghcr.io/hahn-kev-bot/ai-task-system` on every push to `main`. Make a folder (for example `~/aitasks`), download `compose.yaml` into it:

```
curl -fsSLO https://raw.githubusercontent.com/hahn-kev-bot/ai-task-system/main/compose.yaml
```

and create `.env` beside it:

```
AITASKS_PERSON=kevin
AITASKS_ACCESS_TEAM=<your Zero Trust team name, the part before .cloudflareaccess.com>
AITASKS_ACCESS_AUD=<the AUD tag>
AITASKS_ACCESS_EMAILS=<your email, comma-separated if several>
AITASKS_ACCESS_SYNC_CLIENT=<the service token's Client ID, ending in .access>
# Optional: pin a release (for example 0.1.5) instead of following latest.
# AITASKS_VERSION=latest
```

`AITASKS_PERSON` must be the same on the VPS and the laptop. The laptop defaults to your Windows user name in lower case.

Pick how the tunnel reaches the container (comments in `compose.yaml`), then:

```
docker compose pull
docker compose up -d
```

To update later, run the same two commands. To build from source instead, clone the repository and run `docker build -t ghcr.io/hahn-kev-bot/ai-task-system:latest .` before `docker compose up -d`.

Open `https://tasks.<your domain>` on the phone. After the Access login you should see the UI, empty until the laptop first syncs.

### Installing it on the phone

The UI is an installable web app: once installed it opens full screen from the home screen, without the browser's bars.

- **Android (Chrome):** menu → **Add to Home screen** → **Install**.
- **iPhone (Safari):** Share → **Add to Home Screen**.

Android builds the installed app on Google's servers, which fetch the manifest and icons without your Access cookie. So those files must get past Access. The server already serves them without a token (they hold no data); Cloudflare needs a matching exception:

1. Access → Applications → **Add an application** → Self-hosted.
2. Name it, for example, "Tasks install files". Add two public hostnames on the same domain: path `manifest.webmanifest`, and path `icons/*`.
3. One policy: action **Bypass**, include **Everyone**.

Access picks the most specific application for a path, so everything else stays behind the main application. If the install shows a generic icon or opens with the browser bars, this exception is missing.

## 3. Laptop

Create `%LOCALAPPDATA%\AiTasks\settings.json`:

```json
{
  "AITASKS_SYNC_URL": "https://tasks.<your domain>",
  "AITASKS_SYNC_CLIENT_ID": "<Client ID>",
  "AITASKS_SYNC_CLIENT_SECRET": "<Client Secret>"
}
```

Restart the host. It syncs right after each change and every 20 seconds otherwise, so a phone capture reaches the laptop within that time. The first sync sends everything the laptop has. If sync fails, the laptop UI says why in its header.

## Optional: a Claude session beside the server

If a Claude Code session runs on the VPS in its own container, the server can serve it the same tools the laptop's Claude has. Then tasks can be edited from that session while the laptop is off.

1. Put a random key of at least 32 characters in `.env` as `AITASKS_MCP_KEY` (for example `openssl rand -hex 32`). The tools now answer at `http://aitasks:8081/mcp`, and only to that key.
2. Create a Docker network that only this container and Claude's container join, and add the server to it. Do not publish port 8081 and do not route the tunnel to it: Cloudflare Access does not protect that port, the key does.
3. In Claude's container: `claude mcp add --transport http --scope user aitasks http://aitasks:8081/mcp --header "Authorization: Bearer <key>"`.

The port serves `/mcp` and nothing else; the public port never serves `/mcp`. An unattended run names itself with the header `X-AiTasks-Actor: triage` or `sweep`.

## Checks

- `curl -i https://tasks.<your domain>/api/board` without logging in should give Cloudflare's login redirect, never task data.
- From the VPS itself, `curl -i http://localhost:8088/api/board` should give `401`: the server refuses anything without an Access token, even from the local machine.
- `docker compose logs aitasks` shows rejected tokens with the reason.

## Rules

- Never copy `tasks.sqlite` from one machine to another to "seed" it. Each copy has its own replica id, and two machines sharing one will silently stop syncing correctly. Start the new machine empty and let sync fill it.
- Back up the `aitasks-data` volume. The laptop is a second full copy, but only while it has synced.
- One person per deployment for now. Everyone in `AITASKS_ACCESS_EMAILS` sees and edits the same tasks.

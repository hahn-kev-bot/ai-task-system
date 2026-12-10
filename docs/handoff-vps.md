# Handoff: set up the AI Tasks server on the VPS

For an agent with shell access to Kevin's VPS. Kevin wrote none of this; he asked for it to be handed to you. Ask him whenever this says to.

## What you are setting up

AI Tasks is Kevin's task system. A Windows app on his laptop holds the main copy and syncs with a copy on the VPS, which serves the same web UI to his phone. Repository: https://github.com/hahn-kev-bot/ai-task-system. The full guide is [docs/deploy.md](deploy.md); this file is the checklist.

```
phone ──▶ Cloudflare Access (login) ──▶ tunnel ──▶ aitasks container (server mode)
laptop app ──▶ Cloudflare Access (service token) ──▶ tunnel ──▶ /sync on the same container
```

- The VPS runs Docker and is reachable only through a Cloudflare tunnel. Keep it that way: never publish the container on a public port.
- The container has no login page. It trusts only a valid Cloudflare Access token, checked against Cloudflare's keys, so the Access application must exist before anything works.
- Image: `ghcr.io/hahn-kev-bot/ai-task-system:latest`, published by CI on every push to `main`.

## Steps

1. **Find out how cloudflared runs on the VPS.** It may be a host service or a container. This decides whether the tunnel points at `http://localhost:8088` or at `http://aitasks:8080` on cloudflared's Docker network. The comments in `compose.yaml` cover both.
2. **Ask Kevin for the hostname**, for example `tasks.<his domain>`.
3. **Cloudflare**: do this with the API if you have a token for it, otherwise give Kevin the dashboard steps from [deploy.md §1](deploy.md#1-cloudflare).
   - Add a public hostname to the tunnel for that hostname, pointing at the container.
   - Create a self-hosted Access application for the hostname, with two policies:
     - **Allow**, including Kevin's email. Ask him which address.
     - **Service Auth**, including a new service token.
   - Create the service token and record its Client ID.
   - Record the application's AUD tag and the Zero Trust team name (the part before `.cloudflareaccess.com`).
4. **Deploy.** Make `~/aitasks`, download `compose.yaml` (the command is in [deploy.md §2](deploy.md#2-vps)), and write `.env`:

   ```
   AITASKS_PERSON=kevin
   AITASKS_ACCESS_TEAM=<team name>
   AITASKS_ACCESS_AUD=<AUD tag>
   AITASKS_ACCESS_EMAILS=<Kevin's email>
   AITASKS_ACCESS_SYNC_CLIENT=<service token Client ID>
   ```

   If cloudflared is a container, edit `compose.yaml`: remove `ports` and join cloudflared's network. Then run `docker compose pull && docker compose up -d`.

   If the pull is refused (`denied` or `unauthorized`), the image is still private. Ask Kevin to make the `ai-task-system` package public on GitHub (the bot account's Packages → the package → Package settings → Change visibility). Don't log in to ghcr with a personal token.
5. **Check it**:
   - `curl -s localhost:8088/healthz` (or from cloudflared's network) returns `ok`.
   - `curl -i localhost:8088/api/board` returns `401`: no token, no data.
   - `curl -i https://<hostname>/api/board` returns Cloudflare's login redirect, never task data.
   - `docker compose logs aitasks` shows no startup errors.
6. **Hand the secret to Kevin, not to chat.** The service token's Client Secret is shown once, and only the laptop needs it. Don't write it in your reply, a file, a commit or a ticket. If you created the token through the API, tell Kevin it exists and have him create a fresh secret in the dashboard. That is safer than moving the secret through you.

## When you are done

Tell Kevin:

- the hostname
- the service token's Client ID (not the secret)
- what you checked, and what you could not

He then puts the URL, Client ID and secret in `%LOCALAPPDATA%\AiTasks\settings.json` on the laptop ([deploy.md §3](deploy.md#3-laptop)) and restarts the app from its tray icon.

## Rules

- Never copy a `tasks.sqlite` onto the VPS. The server starts empty and the laptop fills it on its first sync.
- Back up the `aitasks-data` volume however other volumes on this VPS are backed up.
- The server runs no Claude and needs no Anthropic credentials.

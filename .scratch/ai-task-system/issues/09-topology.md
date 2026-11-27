# Which pieces run where and how Claude talks to them

Type: grilling
Status: open
Blocked by: 05, 15

## Question

What are the running pieces (VPS replica, laptop replica, UI host with capture, the runner on the laptop that does triage and the sweep) and their responsibilities? How does Claude reach a replica on the same machine (MCP server on localhost or a CLI), what operations does that surface expose, and what on the VPS is exposed through the Cloudflare tunnel?

## Provisional choice in code

2026-11-23, taken to start building; still open to change: One local process on the laptop serves the MCP tools over HTTP on loopback, the UI's API and the UI. Unattended runs name themselves with an `X-AiTasks-Actor` header. The VPS replica and sync are not built.

2026-11-23, later: the VPS replica is built. The same program runs in server mode: full replica, UI and three sync endpoints, no Claude tools. The laptop starts every sync, after each write and every 20 seconds. Deployment is a Docker image behind the person's Cloudflare tunnel; see `docs/deploy.md`. Not yet deployed.

2026-11-27: the laptop host is an installed Windows app, not a Windows service: a windowless process with a tray icon, started at login by a Startup shortcut, packaged with Velopack. A service was rejected because Velopack installs per user without administrator rights, and a service would run as another account with a different data folder. The code is public at github.com/hahn-kev-bot/ai-task-system; every push to `main` is released and installed copies update themselves. See `docs/install.md`.

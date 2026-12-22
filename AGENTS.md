# AI Task System

An AI-managed task system for home and work. Claude is the main editor; the person talks, glances and checks things off.

- Vocabulary: [GLOSSARY.md](GLOSSARY.md). Use its terms. In code a Task is `TaskItem`, because `Task` is taken in .NET.
- Decisions and open questions: the wayfinder map at [.scratch/ai-task-system/map.md](.scratch/ai-task-system/map.md). Building began before the map was finished, so open tickets there hold provisional choices already made in code.

## Layout

- `src/AiTasks.Core`: entities, Harmony change types, and `Board`, the only read and write path. Every write names an `Actor`.
- `src/AiTasks.Core/Workflows/*.md`: the Workflows projects can follow, embedded in the app. Only the `## Stage` headings (in order) and a stage's "Final." mean anything to code; the rest is instructions Claude reads. A same-named file in `<data>/workflows` overrides one on that machine only.
- `src/AiTasks.Host`: one program in two modes (`AITASKS_MODE`). `local`, the laptop: loopback only, serves Claude's MCP tools (`/mcp`), the UI's API (`/api`) and the UI (`wwwroot/index.html`, no build step), and starts syncs. `server`, the VPS: verifies a Cloudflare Access token on every request, serves the API, the UI and the sync endpoints (`/sync`), and has no MCP tools unless `AITASKS_MCP_KEY` is set: then it serves them on a second port, to that key alone (`McpDoor.cs`), for a Claude session on the same Docker network.
- `tests/AiTasks.Tests`: tests against real SQLite files, including both modes of the host syncing with each other.
- `src/AiTasks.Host/Desktop.cs`: the installed Windows app (tray icon, single instance, self-update), compiled only with `-p:Desktop=true`.
- `docs/handoff-vps.md`: the checklist given to the agent that sets up the VPS.
- `docs/deploy.md`: how the VPS replica, Cloudflare Access and the laptop's sync are set up.
- `docs/install.md`: installing the laptop app, and how releases and updates work.
- `spikes/`: throwaway code from planning. Leave it out of the solution.
- `docs/research/`: findings from planning, one file per question.

## Commands

- Build: `dotnet build`
- Test: `dotnet test`
- Desktop build: `dotnet publish src/AiTasks.Host -c Release -r win-x64 --self-contained -p:Desktop=true -o artifacts/publish`. Every push to `main` releases it (`.github/workflows/release.yml`).
- Run: `dotnet run --project src/AiTasks.Host`, then open `http://127.0.0.1:5072`. Data goes to `%LOCALAPPDATA%\AiTasks`; set `AITASKS_DATA` to use another folder, and always do so when experimenting.

## Rules that are easy to break

- Change types are stored forever. Add a new type and a new model version in `Kernel.Configure`; leave released ones as they are.
- A change to an entity's shape needs an EF migration: `dotnet ef migrations add <Name> --project src/AiTasks.Core --startup-project src/AiTasks.Core`. Migrations run at startup.
- Never copy a `tasks.sqlite` between machines: each holds its own replica id. A new replica starts empty and syncs.
- The Velopack pack id is `AiTasks.Desktop` and must never become `AiTasks`: Velopack owns `%LOCALAPPDATA%\<pack id>` and deletes it on uninstall, and `%LOCALAPPDATA%\AiTasks` holds the database.
- Quit the installed app before `dotnet run`: both use port 5072 and the same database.
- Local mode binds to loopback and trusts every caller. Server mode trusts nothing without a verified Access token; keep it that way when adding endpoints, which are covered by the middleware unless they are mapped before it. The one exception is the tools' port (`McpDoor`): it takes a key instead, serves only `/mcp`, and must stay off the tunnel and off published ports.

## Issue tracker

Local markdown. Tickets are `.scratch/ai-task-system/issues/NN-<slug>.md` with `Type:`, `Status:` (open/claimed/resolved) and `Blocked by:` lines. Resolve by appending `## Answer`, setting `Status: resolved`, and adding a pointer to the map's Decisions so far.

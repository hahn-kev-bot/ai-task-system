# Installing the laptop app

The laptop runs the host as a small Windows app: no window, a tray icon, started at login. It serves the UI and Claude's tools at `http://127.0.0.1:5072`.

## Install

1. Quit any copy started with `dotnet run`. Both use port 5072 and the same database.
2. Download `AiTasks.Desktop-win-Setup.exe` from the [latest release](https://github.com/hahn-kev-bot/ai-task-system/releases/latest) and run it. It needs no administrator rights. The installer is unsigned, so Windows SmartScreen warns the first time: choose **More info**, then **Run anyway**.
3. The app starts and a blue tick appears in the tray. Click it to open the UI.

The installer adds a Start menu shortcut and a Startup shortcut, so the app starts with each login.

## Where things live

| What | Where |
|---|---|
| The app | `%LOCALAPPDATA%\AiTasks.Desktop` |
| The database and `settings.json` | `%LOCALAPPDATA%\AiTasks` |
| The reason for a crash at startup | `%LOCALAPPDATA%\AiTasks\crash.log` |

Uninstalling (Settings → Apps → AI Tasks) removes the app and leaves the database alone.

## The tray menu

- **Open AI Tasks**: the UI in the browser. A left click on the icon does the same, and so does starting the app a second time.
- A line saying whether sync is working, and the installed version.
- **Restart to update**: shown once a newer version is downloaded.
- **Quit**: stops the app, and with it Claude's tools, until the next login or until it is started from the Start menu.

## Updates

Every push to `main` that passes the tests becomes a release. The app checks for one at startup and every six hours, and downloads it in the background. It never restarts by itself: the update is applied at the next start, or at once with **Restart to update**.

## Importing Google Tasks

If your Google Tasks are mirrored into a spreadsheet (columns List, Title, Notes, Due, Status, Link, Sync, Task ID, List ID, Updated), add its id to `%LOCALAPPDATA%\AiTasks\settings.json`:

```json
{ "AITASKS_GOOGLE_TASKS_SHEET": "<the id from the sheet's URL>" }
```

Then ask Claude to "import my Google tasks". It reads the sheet with the Google Sheets connector, brings in open tasks it hasn't seen (keeping each email's link), and completes tasks you finished in Google Tasks. It never writes to the sheet. Restart the app after editing settings.

## Claude

Claude Code reaches the app through the `aitasks` MCP server at `http://127.0.0.1:5072/mcp`:

```
claude mcp add --transport http --scope user aitasks http://127.0.0.1:5072/mcp
```

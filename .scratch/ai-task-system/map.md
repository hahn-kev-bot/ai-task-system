# Map: AI task system

Label: wayfinder:map

## Destination

A locked architecture spec plus a defined MVP slice for the AI task system, ready to hand to a build effort. Nothing left to decide before building starts.

## Notes

- Domain: a personal, AI-managed task system. Read [GLOSSARY.md](../../GLOSSARY.md) and [AGENTS.md](../../AGENTS.md) first.
- Skills: `grilling` and `domain-modeling` for grilling tickets, `research` for research tickets, `prototype` for prototype tickets.
- Building began on 2026-11-23 at the person's request, before the map was finished. Open tickets may carry a "Provisional choice in code" section: that is what the code does today, not a settled decision. Work a ticket to confirm or change it.
- Fixed inputs from charting (2026-11-20), not open for re-litigation:
  - Runs on a Claude subscription. No API keys, so the server holds no model access; intelligence exists only inside a Claude session.
  - Claude is the primary editor, from the laptop. There is also a UI for viewing tasks, checking them off, and capturing raw text into the inbox.
  - Backend is .NET on Harmony (CRDT, .NET only). Replicas in MVP: the VPS and a local .NET process on the laptop that Claude Code talks to and that serves the UI on localhost. The phone uses the UI on the VPS, online only, and never talks to Claude about tasks.
  - Organisation: Area → Project → Task, plus tags. Areas belong to the person; Claude may reshape projects and tags.
  - Autonomy: Claude makes small changes freely (retag, reorder, file new tasks) and asks before large ones (merging projects, deleting, closing).
  - Claude reaches the system only through an MCP server or CLI on the same machine as a replica. There is no account-level connector: the Claude account is a Team plan and the person cannot add one.
  - Claude runs only on the laptop: editing, triage of the inbox, and the sweep. The VPS runs no Claude, so captures wait until the laptop is next awake.
  - The scheduled sweep is in the MVP. It marks a task done only from linked-thing state (PR merged, issue closed, thread replied to), visibly attributed and revertible.
  - Links are references only. The link model must not assume Claude is the only thing that can resolve one.
  - Interop means no lock-in: a native model, with a standard as the export boundary.
  - The laptop host is an installed app that starts at login and updates itself from the public repository's releases; it is not a Windows service.
  - The VPS has no sign-in page. Cloudflare Access signs the person in and the server verifies its token on every request; the laptop syncs with an Access service token.
  - One user for now; the architecture supports several. Task titles and email subjects may live on the personal VPS.

## Decisions so far

<!-- one line per closed ticket -->

- [What Claude Duet is and how it could drive proactive work](issues/01-claude-duet.md): a proactive agent app in research preview; treat it as an optional extra client, not the base for the sweep. Its reach to custom connectors is unconfirmed.
- [How the Claude phone app reaches a self-hosted connector](issues/02-phone-access.md): yes per the docs, as a custom connector over public HTTPS with OAuth 2.1; the server runs its own sign-in. Mobile use is untested.
- [Which todo interop standards exist and what they cannot express](issues/03-todo-interop-standards.md): iCalendar VTODO is the only real standard; export `.ics` plus a full JSON dump, and match its four states natively.
- [What can run a scheduled Claude session on a subscription](issues/04-scheduled-sweep-mechanisms.md): a cloud scheduled task, hourly at most, reaching Gmail and the VPS connector; headless `claude -p` is rejected. GitHub reach and failure notices are unconfirmed.
- [Prove the connector path end to end](issues/14-connector-path-check.md): not available, because the Team account cannot add a custom connector. Phone capture moves into the UI, and triage and the sweep move to Claude on the laptop. This supersedes the cloud scheduled task and the OAuth connector in the decisions above.
- [Prove the unattended runner on the laptop](issues/15-unattended-runners.md): assumed to work, not shown. A headless run reached Gmail, GitHub and a local MCP server; the Desktop scheduled task itself is untested.
- [What Harmony gives us and where it stops](issues/05-harmony-fit.md): it supplies sync logic and per-commit attribution; we build the HTTP transport, one SQLite database per user, per-entity history and all of undo.
- [Let a Claude session beside the server use its tools](issues/16-claude-beside-the-server.md): the server serves Claude's tools on a second port behind a shared key, on a private Docker network, for the Claude session in the VPS's own container. Supersedes "Claude runs only on the laptop" and takes "running Claude on the VPS" out of Out of scope; where triage and the sweep run is still open.

- 2026-12-10, consulting projects: a Project can follow a Workflow and has a Stage, a Client and project-level links. The Consulting workflow is Lead, Scoping, Proposal, Agreed, Delivery, Handover, Closed, with Lost off the path; each project gets a Drive folder. No billing or hour tracking. Email capture comes from the person's work account only, through Google Tasks and the Apps Script that already writes their spreadsheet (2026-12-10: built as a Claude-driven import. The sheet's Link column already holds each email's Gmail thread, so Claude reads the sheet with the Sheets connector and dedupes by `gtask:<Task ID>`; no new Apps Script and no VPS needed. It never writes to the sheet.)

## Not yet specified

- What gets built next, and in what order: the VPS replica with sync and sign-in, the sweep and triage prompts, the change feed and undo, export. The MVP slice ticket decides this.
- Backup of the VPS database volume.
- UI technology: which stack serves the same view from the laptop replica and the VPS. Waits on the UI prototype and the topology decision.
- Export: which standard to export to and what is lost in translation. Waits on the interop research and the domain model.
- Time: due dates, recurrence, reminders and whether anything notifies the person. Likely surfaces inside the domain model ticket.
- Capture paths beyond the UI (share sheet, an email address, voice), if any are wanted.
- What the person sees of an inbox entry between capture and triage, and what triage may do with an entry it cannot make sense of.

## Out of scope

- App-held Gmail and GitHub connections, and sending email from the app: a future milestone with its own security design.
- An offline PWA or any replica in the browser: later milestone.
- Inferring that a task is done from activity (commits, sent mail, calendar): later milestone.
- Live sync with other task apps (CalDAV and similar): only export is wanted.
- Structured import of existing tasks: the first sweep is the import.
- Talking to Claude about tasks from the phone, a public MCP connector with OAuth, cloud scheduled tasks, and Claude Duet as a client: all need an account-level connector the person cannot add. Returns only if the account changes.
- Running Claude on the VPS (for triage while the laptop is off): deferred by the person as a later plan. It needs a year-long token for the Team account on a personal VPS.
- Team features: several users may each have their own tasks, but there is no shared work.

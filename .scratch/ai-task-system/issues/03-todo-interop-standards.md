# Which todo interop standards exist and what they cannot express

Type: research
Status: resolved
Blocked by: none

## Question

Which interoperable formats exist for tasks (iCalendar VTODO and CalDAV, JMAP Tasks, Taskwarrior, todo.txt, others worth knowing)? For each: its data model, how alive it is, and what it cannot express of our needs (area, project, tags, links to external things, change attribution). Recommend an export target for a no-lock-in goal.

## Answer

Findings: [docs/research/todo-interop-standards.md](../../../docs/research/todo-interop-standards.md)

One real interop standard exists: iCalendar `VTODO` (RFC 5545), extended by RFC 9253 (relationships, `LINK`, `REFID`) and RFC 10051 (task extensions, October 2026), and read by many CalDAV clients. JSCalendar `Task` (RFC 8984) and JMAP Tasks (draft -07, still a working group draft) are a cleaner JSON model with no confirmed reader. Taskwarrior JSON and todo.txt are single-tool formats; Microsoft To Do and Google Tasks are vendor APIs.

None expresses Area → Project → Task as three typed levels (containers do not nest; a project becomes a parent task, a `REFID` or a category). None records who changed a task. Tags and links map well: `CATEGORIES`, and `URL` / `LINK` with a relation and label.

Worth matching natively: UUID id, the four RFC 5545 states (needs-action, in-process, completed, cancelled) with a separate completed timestamp, priority reducible to high/medium/low, date-or-datetime due, flat string tags, and links as URL + label + kind + external id.

Recommended export: `.ics` of `VTODO`s, one calendar per Area, together with a full JSON dump of the native model. The dump is what prevents lock-in, since the `.ics` loses attribution and the project level.

Unconfirmed: client support for `LINK`/`REFID`, any JMAP Tasks implementation, Ical.Net `VTODO` support.

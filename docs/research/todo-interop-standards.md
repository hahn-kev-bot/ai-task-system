# Todo interop standards: what exists and what they cannot express

Research for ticket [03](../../.scratch/ai-task-system/issues/03-todo-interop-standards.md). Researched 2026-11-20.

Scope: formats a task export could target. Live sync is out of scope, so protocols (CalDAV, JMAP) matter here only for the data shape they carry and for who can read it.

How the sources were read: every document below was fetched from its owner on 2026-11-20, but through a tool that returns a model's summary of the page, not the raw text. Section numbers and quoted phrases come from those summaries. Before the export mapping is implemented, re-read the cited sections directly. Items I could not confirm are collected under [Unconfirmed](#unconfirmed).

## Short answer

There is one real interop standard for tasks: the iCalendar `VTODO` component (RFC 5545), carried over CalDAV. Everything else is either a newer IETF data model with no confirmed client support (JSCalendar `Task`, JMAP Tasks), a single tool's format (Taskwarrior JSON, todo.txt), or a vendor API (Microsoft To Do, Google Tasks).

No format expresses Area → Project → Task as three distinct levels, and none records who made a change to a task in the task data itself. Tags and links map well in most.

Recommended export: `.ics` files of `VTODO` components, one calendar per Area, plus a complete dump of the native model as JSON. The `.ics` gives portability into other apps; the native dump is what actually prevents lock-in, because the `.ics` is lossy.

## Formats

### iCalendar VTODO (RFC 5545) and its extensions

**Status.** RFC 5545 is the IETF Standards Track definition of iCalendar; `VTODO` is its to-do component ([RFC 5545 §3.6.2](https://www.rfc-editor.org/rfc/rfc5545.txt)). Two Standards Track RFCs extend it for tasks:

- RFC 9253, "Support for iCalendar Relationships", August 2022, updates RFC 5545 ([RFC 9253](https://www.rfc-editor.org/rfc/rfc9253.txt)).
- RFC 10051, "Task Extensions to iCalendar", October 2026, updates RFC 5545 ([RFC 10051](https://www.rfc-editor.org/rfc/rfc10051.txt), [datatracker](https://datatracker.ietf.org/doc/draft-ietf-calext-ical-tasks/)). Its own abstract says `VTODO` "has seen limited adoption and use, mainly for personal reminders and to-do lists."

**Fields** ([RFC 5545 §3.6.2](https://www.rfc-editor.org/rfc/rfc5545.txt)):

- Required: `UID`, `DTSTAMP`.
- At most once: `SUMMARY`, `DESCRIPTION`, `STATUS`, `PRIORITY`, `PERCENT-COMPLETE`, `COMPLETED`, `CREATED`, `LAST-MODIFIED`, `SEQUENCE`, `DTSTART`, `DUE` or `DURATION` (not both), `URL`, `ORGANIZER`, `CLASS`, `LOCATION`, `GEO`, `RECURRENCE-ID`, `RRULE` (should not repeat).
- Repeatable: `CATEGORIES`, `RELATED-TO`, `ATTACH`, `ATTENDEE`, `COMMENT`, `CONTACT`, `EXDATE`, `RDATE`, `RESOURCES`, `X-` properties and IANA properties. `VALARM` sub-components carry reminders.
- `X-` and IANA properties are allowed in any component and consumers may ignore them (§3.8.8).

**States.** `STATUS` on a `VTODO` is one of `NEEDS-ACTION`, `IN-PROCESS`, `COMPLETED`, `CANCELLED` ([RFC 5545 §3.8.1.11](https://www.rfc-editor.org/rfc/rfc5545.txt)). RFC 10051 adds `PENDING` and `FAILED`, a `SUBSTATE` property (`OK`, `ERROR`, `SUSPENDED`), and a `VSTATUS` component that timestamps status changes with a reason ([RFC 10051 §11.2, §12.1](https://www.rfc-editor.org/rfc/rfc10051.txt)). `COMPLETED` is a UTC date-time (§3.8.2.1). `PERCENT-COMPLETE` is 0 to 100 (§3.8.1.8).

**Priority.** Integer 0 to 9: 0 undefined, 1 highest, 9 lowest; 1 to 4 read as high, 5 medium, 6 to 9 low ([RFC 5545 §3.8.1.9](https://www.rfc-editor.org/rfc/rfc5545.txt)).

**Dates.** `DUE` may be a date-time or a plain date (§3.8.2.3). `CREATED`, `LAST-MODIFIED` and `DTSTAMP` are UTC (§3.8.7).

**Hierarchy.** `RELATED-TO` holds another component's `UID`; the default relation is `PARENT`, with `CHILD` and `SIBLING` as alternatives ([RFC 5545 §3.8.4.5, §3.2.15](https://www.rfc-editor.org/rfc/rfc5545.txt)). RFC 9253 adds `DEPENDS-ON`, `FIRST`, `NEXT`, four temporal relations (`FINISHTOSTART` and siblings) and a `GAP` parameter ([RFC 9253 §4 to §6](https://www.rfc-editor.org/rfc/rfc9253.txt)). There is no project or list entity inside the format. A list is the containing calendar. In CalDAV, calendar collections must not nest ([RFC 4791 §4.2](https://www.rfc-editor.org/rfc/rfc4791.txt)), so the container gives exactly one level.

**Grouping other than hierarchy.** RFC 9253 adds `REFID`, "a key for associated iCalendar entities" in free text, and `CONCEPT`, a URI-valued formal category ([RFC 9253 §8.1, §8.3](https://www.rfc-editor.org/rfc/rfc9253.txt)). RFC 10051 suggests `REFID` for grouping tasks under a shared key such as a project name ([RFC 10051 §4.2](https://www.rfc-editor.org/rfc/rfc10051.txt)).

**Tags.** `CATEGORIES`, comma-separated text, repeatable ([RFC 5545 §3.8.1.2](https://www.rfc-editor.org/rfc/rfc5545.txt)).

**Links.** Three places:

- `URL`, once per component, described as pointing to a more dynamic version of the same data (§3.8.4.6).
- `ATTACH`, repeatable, default value type URI (§3.8.1.1).
- `LINK` (RFC 9253 §8.2), repeatable, "a reference to external information related to a component", with a mandatory `LINKREL` parameter (a URI or a registered link relation from RFC 8288) and an optional `LABEL`. Example from the RFC: `LINK;LINKREL=SOURCE;LABEL=Venue;VALUE=URI:https://example.com/events` ([RFC 9253 §6.1, §8.2](https://www.rfc-editor.org/rfc/rfc9253.txt)).

**Recurrence.** `RRULE`, `RDATE`, `EXDATE`, `RECURRENCE-ID`; `DTSTART` is required when `RRULE` is present ([RFC 5545 §3.8.5.3, §3.8.2.4](https://www.rfc-editor.org/rfc/rfc5545.txt)).

**Who implements it.** CalDAV (RFC 4791, Standards Track, March 2007) stores each `VTODO` as its own resource in a calendar collection; a server may restrict which component types a collection accepts ([RFC 4791 §4.1, §5.2.3](https://www.rfc-editor.org/rfc/rfc4791.txt)). Nextcloud Tasks is a CalDAV `VTODO` client and lists more than fifteen apps that sync with it, among them Apple Reminders, DAVx5, Thunderbird, vdirsyncer and jtx Board ([Nextcloud Tasks README](https://github.com/nextcloud/tasks)). Its task model shows what real clients actually read and write: `related-to` (parent), `categories` (tags), `status` with the four RFC 5545 values, `priority`, `percent-complete`, `completed`, `due`, `dtstart`, `rrule`, `url`, plus the non-standard `x-apple-sort-order`, `x-pinned`, `x-oc-hidesubtasks` ([nextcloud/tasks `src/models/task.js`](https://github.com/nextcloud/tasks/blob/master/src/models/task.js)). On .NET, Ical.Net is an MIT-licensed RFC 5545 library targeting .NET 8 and .NET 10 ([ical-org/ical.net](https://github.com/ical-org/ical.net)).

**What it cannot express of our needs.**

- Area → Project → Task: only two native levels exist (calendar, then parent/child between tasks). A Project is either a parent `VTODO` (then it looks like a checkable task), a `REFID` or a category. No reader will reconstruct three typed levels.
- Tags: fits (`CATEGORIES`). No tag identity or colour.
- Links: `LINK` fits "where it is and what it is called" (`LINKREL` + `LABEL` + URI). It has no field for link kind (email thread, issue, PR) beyond what `LINKREL` or a URI scheme can say, and no field for last-seen state of the linked thing. Whether clients display `LINK` is unconfirmed; `URL` is the safe one and holds a single value.
- Change attribution: none. `LAST-MODIFIED` and `SEQUENCE` say when and how often, not who. `ORGANIZER` is a scheduling role. `VSTATUS` in RFC 10051 records when and why a status changed, with no actor property. CalDAV adds none ([RFC 4791](https://www.rfc-editor.org/rfc/rfc4791.txt)). Attribution would have to go in `X-` properties that nothing else reads.
- Manual order: not in the standard; clients use `X-APPLE-SORT-ORDER`.

### JSCalendar Task (RFC 8984) and JMAP Tasks (draft)

**Status.** JSCalendar is RFC 8984, Standards Track, July 2021; it defines a JSON `Task` object alongside `Event` and `Group` ([RFC 8984](https://www.rfc-editor.org/rfc/rfc8984.txt)). A replacement, JSCalendar 2.0 (`draft-ietf-calext-jscalendarbis-23`), is in IETF Last Call ending 2026-11-26 and will obsolete RFC 8984 ([datatracker](https://datatracker.ietf.org/doc/draft-ietf-calext-jscalendarbis/)). JMAP Tasks is `draft-ietf-jmap-tasks-07`, dated 2026-11-19, an active working group draft intended for Proposed Standard, not yet with the IESG; authors are from Fastmail and audriga ([datatracker](https://datatracker.ietf.org/doc/draft-ietf-jmap-tasks/)). It defines a JMAP `Task` as a JSCalendar 2.0 `Task` plus server properties, so it depends on a document that is itself not yet an RFC ([draft-ietf-jmap-tasks-07 §1.4, §4](https://www.ietf.org/archive/id/draft-ietf-jmap-tasks-07.txt)).

**Fields** ([RFC 8984 §4, §5.2](https://www.rfc-editor.org/rfc/rfc8984.txt)): `uid`, `title`, `description`, `created`, `updated`, `sequence`, `prodId`, `relatedTo`, `links`, `keywords`, `categories`, `color`, `recurrenceRules`, `priority` (0 to 9, same meaning as iCalendar), `privacy`, `participants`, `alerts`; task-specific `due`, `start`, `estimatedDuration`, `percentComplete`, `progress`, `progressUpdated`. Vendor properties are allowed with a domain prefix, for example `example.com:customprop` (§3.3).

**States.** `progress`: `needs-action`, `in-process`, `completed`, `failed`, `cancelled` ([RFC 8984 §5.2.5](https://www.rfc-editor.org/rfc/rfc8984.txt)).

**Hierarchy.** `relatedTo` maps a UID to relation types `parent`, `child`, `first`, `next` (§1.4.10, §4.1.3). JMAP Tasks adds `TaskList` (name, description, colour, sort order, sharing) and puts each task in one or more lists through `taskListIds`; it defines no nesting of lists and no hierarchy of its own ([draft-ietf-jmap-tasks-07 §3, §4](https://www.ietf.org/archive/id/draft-ietf-jmap-tasks-07.txt)).

**Tags.** `keywords` is a set of free strings; `categories` is a set of URIs ([RFC 8984 §4.2.9, §4.2.10](https://www.rfc-editor.org/rfc/rfc8984.txt)).

**Links.** `links` is a map of `Link` objects with `href`, `rel` (an IANA link relation), `title`, `contentType`, `display` (§1.4.11). This is the cleanest standard link shape found.

**Attribution.** The task object has none: `updated` is a time and `prodId` names the software, not the person ([RFC 8984 §4.1.4, §4.1.6](https://www.rfc-editor.org/rfc/rfc8984.txt)). JMAP Tasks has a separate `TaskNotification` object with `changedBy` (name, email, principal), a change type and a patch, created by the server for changes made by other users ([draft-ietf-jmap-tasks-07 §6](https://www.ietf.org/archive/id/draft-ietf-jmap-tasks-07.txt)). That is the only attribution construct in any format surveyed, and it is a server notification, not part of an exported task.

**What it cannot express of our needs.** Same hierarchy gap as iCalendar (lists do not nest; a project is a parent task or a keyword). Assignment and scheduling are explicitly deferred to a future extension ([draft-ietf-jmap-tasks-07 §1](https://www.ietf.org/archive/id/draft-ietf-jmap-tasks-07.txt)). The larger problem for an export target is that I found no confirmed consumer; the draft has no implementation status section.

### Taskwarrior JSON

**Status.** A single open-source tool's format, documented in the project's own design doc, which states "This document is subject to change" ([task.md in the Taskwarrior repo](https://github.com/GothenburgBitFactory/taskwarrior/blob/develop/doc/devel/rfcs/task.md)). `task export` emits it as a JSON array, one object per task ([export command](https://taskwarrior.org/docs/commands/export/)). The tool is maintained: the latest release shown is v3.5.0, and 3.0 replaced the storage core with TaskChampion ([releases](https://github.com/GothenburgBitFactory/taskwarrior/releases)).

**Fields** ([task.md](https://github.com/GothenburgBitFactory/taskwarrior/blob/develop/doc/devel/rfcs/task.md)): required `uuid`, `status`, `entry`, `description`; optional `start`, `end`, `due`, `until`, `wait`, `scheduled`, `modified`, `recur`, `mask`, `imask`, `parent`, `project`, `priority` (`H`, `M`, `L`), `depends`, `tags`, `annotations` (timestamped notes). Unknown fields are user-defined attributes and must be preserved unchanged.

**States.** `pending`, `completed`, `deleted`, `waiting`, `recurring`. Completed and deleted tasks carry `end`.

**Hierarchy.** `project` is one string in which a dot implies nesting (`Home.Kitchen` sits under `Home`). There are no subtasks: `parent` links a recurrence instance to its template, and `depends` is a blocking relation.

**Tags.** A list of single words without spaces.

**What it cannot express of our needs.** Area and Project collapse into one dotted string, which is the closest fit of any format for a two-level container but carries no identity (renaming a project rewrites every task). No link field: a URL would go in an annotation or a user-defined attribute. No attribution beyond `modified`. Recurrence is a Taskwarrior duration string, not an `RRULE`.

### todo.txt

**Status.** A plain-text convention, one task per line, specified in a single README with no version number ([todo.txt format](https://github.com/todotxt/todo.txt)).

**Model** ([format rules](https://github.com/todotxt/todo.txt/blob/master/README.md)): optional `(A)` to `(Z)` priority, optional creation date, free text, `+project` and `@context` words anywhere in the text, a leading `x ` and optional completion date for done tasks, and `key:value` pairs for anything else (`due:2010-01-02` is the example given).

**States.** Open or complete.

**What it cannot express of our needs.** No task identifier, so nothing can be linked, deduplicated or round-tripped. No hierarchy, no notes, no recurrence, no modification time, no attribution. Due dates and everything beyond the basics are per-tool `key:value` conventions. A `+project` cannot contain spaces. Useful as a human-readable dump, not as an export that preserves the data.

### Microsoft To Do (Graph `todoTask`), de facto

**Status.** A vendor API, current in Graph v1.0 ([todoTask](https://learn.microsoft.com/en-us/graph/api/resources/todotask?view=graph-rest-1.0)).

**Fields.** `id`, `title`, `body`, `status`, `importance` (`low`, `normal`, `high`), `categories`, `createdDateTime`, `lastModifiedDateTime`, `completedDateTime`, `dueDateTime`, `startDateTime`, `reminderDateTime`, `recurrence`; relationships `checklistItems`, `linkedResources`, `attachments`, open extensions.

**States.** `notStarted`, `inProgress`, `completed`, `waitingOnOthers`, `deferred`.

**Hierarchy.** A task belongs to exactly one `todoTaskList`; the list resource has no parent or group property ([todoTaskList](https://learn.microsoft.com/en-us/graph/api/resources/todotasklist?view=graph-rest-1.0)). Below a task there are only `checklistItems`.

**Links.** `linkedResource` is "an item in a partner application related to a todoTask", for example the email a task was created from, with `applicationName`, `displayName`, `externalId`, `webUrl` ([linkedResource](https://learn.microsoft.com/en-us/graph/api/resources/linkedresource?view=graph-rest-1.0)). This is the closest existing shape to the glossary's Link: where the thing lives, what it is called, its id there, and a deep link, with no copy of the content.

**What it cannot express of our needs.** One container level. No attribution. It is an API, not a file format, so "export to it" means writing into a Microsoft account.

### Google Tasks API, de facto

**Status.** A vendor API ([Task resource](https://developers.google.com/workspace/tasks/reference/rest/v1/tasks)).

**Fields.** `id`, `title`, `notes`, `status`, `due`, `completed`, `updated`, `parent`, `position`, `deleted`, `hidden`, `links[]`, `webViewLink`, `assignmentInfo`.

**States.** `needsAction`, `completed`.

**Limits stated by the reference.** `due` keeps only the date; the time is discarded. `links[]` (type such as `email`, a description, a URL) is output only, so an importer cannot set it. Recurrence is not exposed. No tags, no priority. The task list has only a title ([TaskList resource](https://developers.google.com/workspace/tasks/reference/rest/v1/tasklists)).

**What it cannot express of our needs.** Tags, priority, writable links, attribution, and more than list → task → subtask.

### schema.org Action

`Action` has `actionStatus` (`PotentialActionStatus`, `ActiveActionStatus`, `CompletedActionStatus`, `FailedActionStatus`), `agent`, `object`, `target`, `startTime`, `endTime`, `result` ([Action](https://schema.org/Action), [ActionStatusType](https://schema.org/ActionStatusType)). It describes an action someone performed or could perform on a thing. It has no due date, list, project or tag concept, and I found no task application that reads it. Not an export candidate. It is the only vocabulary surveyed with a first-class `agent`, which may be worth a look when the change-attribution record is designed.

## Comparison

| | iCalendar VTODO (+9253, 10051) | JSCalendar / JMAP Tasks | Taskwarrior JSON | todo.txt | MS To Do | Google Tasks |
|---|---|---|---|---|---|---|
| Kind | IETF standard, file format | IETF standard + WG draft | One tool's format | Text convention | Vendor API | Vendor API |
| Stable id | `UID` | `uid` | `uuid` | none | `id` (changes on list move) | `id` |
| States | needs-action, in-process, completed, cancelled (+pending, failed) | needs-action, in-process, completed, failed, cancelled | pending, completed, deleted, waiting, recurring | open, done | notStarted, inProgress, completed, waitingOnOthers, deferred | needsAction, completed |
| Priority | 0 to 9 | 0 to 9 | H, M, L | A to Z | low, normal, high | none |
| Due / start | `DUE` / `DTSTART` | `due` / `start` | `due` / `scheduled`, `wait` | `due:` by convention | `dueDateTime` / `startDateTime` | `due` (date only) / none |
| Recurrence | `RRULE` | `recurrenceRules` | `recur` duration | none | `patternedRecurrence` | not exposed |
| Container levels | 1 (calendar, no nesting) | 1 (TaskList) | dotted `project` string | `+project` word | 1 (list) | 1 (list) |
| Subtasks | `RELATED-TO` parent | `relatedTo` parent | none | none | checklist items only | `parent` |
| Area → Project → Task | no: 2 levels, or project as parent task / `REFID` | no: same | partly: `Area.Project` string, no identity | no | no | no |
| Tags | `CATEGORIES` | `keywords` | `tags` (no spaces) | `@context` (no spaces) | `categories` | none |
| Links | `URL` (one), `ATTACH`, `LINK` + `LINKREL` + `LABEL` | `links` with `href`, `rel`, `title` | none (annotation or UDA) | `key:value` | `linkedResources` (app, name, external id, URL) | `links[]`, read-only |
| Change attribution | none | none on the task; `TaskNotification.changedBy` on a JMAP server | none | none | none | none |
| Extension point | `X-` properties | domain-prefixed properties | UDAs, preserved | `key:value` | open extensions | none |
| Readers today | many CalDAV clients | none confirmed | Taskwarrior and its tools | many small tools | Microsoft only | Google only |

Citations for each cell are in the format sections above.

## Common ground worth matching in the domain model

Fields present in at least four of the six formats:

- A stable unique id (all but todo.txt). iCalendar requires it to be globally unique ([RFC 5545 §3.8.4.7](https://www.rfc-editor.org/rfc/rfc5545.txt)); a UUID satisfies every format.
- Title, as one short line (all).
- Notes or description (all but todo.txt).
- Status, with a completion timestamp distinct from the status (all; todo.txt optional).
- Created and last-modified timestamps (all but todo.txt for modified; Google has no created).
- Due (all; date-only in Google, date or date-time in iCalendar).
- Start or "not before" (iCalendar, JSCalendar, Taskwarrior, Microsoft).
- Priority (all but Google), on scales that all reduce to three levels plus none. iCalendar documents the 0 to 9 ↔ high/medium/low mapping itself.
- Tags as a flat set of strings (all but Google). Two formats forbid spaces.
- Recurrence (iCalendar, JSCalendar, Taskwarrior, Microsoft).
- Parent task (iCalendar, JSCalendar, Google).
- One named container per task (all, in some form).
- Reminders (iCalendar `VALARM`, JSCalendar `alerts`, Microsoft `reminderDateTime`).

States:

- Universal: open and done.
- Shared by the two standards and close to Microsoft's: `needs-action`, `in-process`, `completed`, `cancelled`. Choosing these four as the native status set makes the export lossless for status.
- Outliers: Microsoft `waitingOnOthers` and `deferred`; Taskwarrior `waiting` (which is really "hidden until a date", closer to a start date than a status) and `deleted`; `failed` and `pending` in the newer IETF documents.
- Cancelled is distinct from deleted in both standards. If the native model wants "closed without doing it", `CANCELLED` is the conventional name.

Not conventional anywhere, so the native model is on its own: a typed Area level, a project as a first-class object separate from tasks, manual ordering (only vendor extensions), and attribution of changes.

Link shape: three independent designs converge on the same four parts, which matches the glossary's definition of a Link. A URL, a human label, a relation or kind, and optionally the id in the other system (iCalendar `LINK` + `LABEL` + `LINKREL`; JSCalendar `href` + `title` + `rel`; Microsoft `webUrl` + `displayName` + `applicationName` + `externalId`; Google `link` + `description` + `type`).

## Recommended export target

Export two things together.

1. **iCalendar `.ics` with `VTODO` components, written to RFC 5545 with a small number of RFC 9253 additions.** It is the only format that is both a published standard and read by many independent apps today, it is a plain file so it needs no account or server, and its status and priority vocabularies can be adopted natively so those fields survive unchanged.
2. **A complete dump of the native model as JSON** (all areas, projects, tasks, tags, links and the change history). The `.ics` cannot hold attribution or a typed three-level hierarchy, so on its own it would leave data locked in. The dump is the no-lock-in guarantee; the `.ics` is the convenience for moving into another app.

Suggested mapping for the `.ics`, to be settled in the domain model and export tickets:

| Native | iCalendar | Loss |
|---|---|---|
| Area | one calendar (one `.ics` file, or one CalDAV collection) per Area | none for a two-level reader |
| Project | `REFID` with the project id on each task, plus the project name as the first `CATEGORIES` value or as a parent `VTODO` | project stops being its own kind of thing; see below |
| Task | `VTODO` with `UID`, `SUMMARY`, `DESCRIPTION`, `STATUS`, `COMPLETED`, `CREATED`, `LAST-MODIFIED`, `DUE`, `DTSTART`, `PRIORITY`, `RRULE` | none if the native status set is the RFC 5545 four |
| Tag | `CATEGORIES` | tag identity, if tags have any |
| Link | first link in `URL`; every link as `LINK;LINKREL=...;LABEL=...` | link kind and last-seen state, unless carried in `X-` parameters |
| Change attribution | nothing standard; optionally `X-` properties for "completed by" | everything but what the dump holds |

The open choice is how a Project appears. A parent `VTODO` is what Nextcloud Tasks and similar clients render as a tree ([task model](https://github.com/nextcloud/tasks/blob/master/src/models/task.js)), but it turns a project into something that can be checked off. `REFID` is what RFC 9253 and RFC 10051 intend for this, but I found no evidence that any client reads it. A category is universally displayed but flat and indistinguishable from a tag. Emitting `REFID` always and making the visible representation (parent task or category) an export option covers both.

Not recommended as the target:

- JSCalendar / JMAP Tasks: a better-shaped model (JSON, clean links, same states), but JSCalendar 2.0 and JMAP Tasks are both unpublished and no reader was confirmed. Worth a second look once both are RFCs; a JSCalendar export would be a small addition because the fields line up with `VTODO` nearly one to one.
- Taskwarrior JSON: readable by one tool and declared subject to change.
- todo.txt: drops ids, notes, links and recurrence.
- Microsoft and Google: APIs, not files, and each loses more than `VTODO` does.

## Unconfirmed

- All RFC and draft content was read through summaries of the fetched pages, not raw text. Section numbers should be re-checked before implementation. One summary flagged apparent inconsistencies inside RFC 10051 (the default status, and the section holding `VSTATUS`) and inside RFC 9253 (whether `LINKREL`, `LABEL`, `FMTTYPE`, `LANGUAGE` are required on `LINK`: the prose says optional apart from `LINKREL`, the ABNF as summarised reads otherwise). I did not resolve these.
- Whether any shipping client reads or writes RFC 9253 `LINK`, `REFID`, `CONCEPT` or anything from RFC 10051. I found no evidence either way.
- Whether any server or client implements JMAP Tasks. The draft has no implementation status section and I did not find a product page claiming support.
- What earlier JMAP Tasks drafts contained. Only -07 was read; it has no change log.
- Whether Apple Reminders on iCloud still speaks CalDAV `VTODO`. Nextcloud lists Apple Reminders as a client of its CalDAV server, which is a different question. Apple's own statement was not found.
- How Tasks.org and Thunderbird map subtasks and tags. Only Nextcloud Tasks was checked at source level.
- Whether Ical.Net serialises `VTODO` and custom properties such as `LINK`. Its README claims full RFC 5545 compliance but does not mention to-dos.
- The year of Taskwarrior v3.5.0 (the releases page showed "16 Aug" only), and the official taskwarrior.org URL of the JSON format doc (the old URL returned 404; the copy in the source repository was used).
- RFC 7986 (calendar `NAME`, `COLOR`) was not read; it may be the right way to name the per-Area calendar.
- Formats not examined: Org mode, Todoist and Things exports, vendor CSVs.

# AI Task System

A personal task system where Claude does the organising and the person mostly talks, glances and checks things off.

## Language

**Task**:
One thing a person is responsible for getting done.
_Avoid_: Todo, item, issue, ticket

**Area**:
A top-level division of a person's responsibilities, such as Home or Work. Areas are stable and owned by the person.
_Avoid_: Context, workspace, category

**Project**:
A grouping of tasks inside one area that Claude may create, merge or rename.
_Avoid_: List, folder, epic

**Tag**:
A free label on a task that cuts across projects.
_Avoid_: Label, category

**Link**:
A reference from a task to something that lives elsewhere, such as an email thread, a GitHub issue or a pull request. It holds where the thing is and what it is called, never a copy of it.
_Avoid_: Attachment, integration, source

**Inbox**:
Where captured text waits, exactly as the person wrote it, until triage.
_Avoid_: Queue, drafts, backlog

**Capture**:
Putting raw text into the inbox without deciding anything about it.
_Avoid_: Dump, quick add

**Triage**:
A Claude session turning inbox entries into tasks, or into changes to existing tasks.
_Avoid_: Processing, filing

**Sweep**:
A scheduled Claude session that checks linked things and mail, files new tasks, and reorganises.
_Avoid_: Sync, cron, job

**Replica**:
One full copy of a person's tasks that can be read and changed on its own and later reconciled with the others.
_Avoid_: Cache, client, mirror

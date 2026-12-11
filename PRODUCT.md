# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

One person, Kevin, running their own home and work tasks. They use it on the laptop at a desk and on the phone on the go, about equally, so neither layout is secondary. Claude is the second user in practice: it does almost all the organising through MCP tools, and the UI is where Kevin sees the result.

## Product Purpose

An AI-managed task system. Kevin talks or captures; Claude turns that into tasks, projects and links, and keeps them organised. The UI exists so that Kevin can:

1. **Capture fast**: get a thought in before it is gone, without deciding where it goes.
2. **See what is due now**: today and overdue, across everything.
3. **Check things off.**
4. **Read what Claude changed**, and why, with a way to undo it. Wanted; not built yet (the change feed).

Success is that Kevin trusts the board enough to stop keeping tasks anywhere else.

## Positioning

Claude is the main editor, not an assistant bolted onto a task app. The UI deliberately does little editing itself: capture, check off, read. Structure (areas, projects, tags, workflow stages) is Claude's to shape, so the UI shows it rather than offering controls for it.

## Operating Context

- Laptop: an installed Windows app (tray icon, self-updating) serving the UI on `http://127.0.0.1:5072`. Claude works against the same data from the laptop.
- Phone: the same UI from a VPS replica behind Cloudflare Access, synced with the laptop every 20 seconds or so.
- Work email and Google Tasks are the main sources of incoming work. Tasks imported from Google Tasks carry a link back to Gmail, Keep or Google Tasks.
- Consulting engagements run as projects on the consulting workflow, from Lead to Closed, each with a Drive folder.

## Capabilities and Constraints

- Vocabulary is in `GLOSSARY.md`: Area > Project > Task, plus tags, Inbox entries (captures), Links, Workflows, Stages and Clients.
- The UI is one static file, `src/AiTasks.Host/wwwroot/index.html`, with no build step. Data comes from `GET /api/board`; the UI writes only captures (`POST /api/capture`) and task state (`POST /api/tasks/{id}/state`).
- Links are references only (URL, label, kind, external id), never the content.
- The UI must work offline-tolerant: it shows the last copy when a load fails, and shows sync errors.
- Undecided: whether the UI will ever edit due dates, titles or project membership directly. Today the answer is no.

## Brand Commitments

None beyond the name "AI Tasks" (the app and installer). Kevin rejected the first design outright. They gave a reference screenshot of another tool of theirs as the style they like; it is a binding reference for the redesign, to be interpreted in new-work, not here.

## Evidence on Hand

- Real data: areas, projects on the consulting workflow, and tasks imported from Google Tasks with Gmail links.
- No users other than Kevin, no testimonials, no marketing surface.

## Product Principles

1. Capture is never more than one step away, on either device.
2. Due now comes first; everything else is a level down.
3. Show Claude's structure, don't make Kevin maintain it.
4. Claude's changes are visible and reversible, so trusting it is safe.
5. Laptop and phone are equal citizens.

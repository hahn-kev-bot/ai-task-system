# Where Claude's free hand ends

Type: grilling
Status: open
Blocked by: 05, 06

## Question

Which concrete changes count as small (done freely) and which as large (ask first)? How is every change attributed (person, Claude in a chat, the sweep), how does the person see what changed, and how is a change undone? How does a pending "ask first" proposal reach the person when the sweep has no one to ask?

## Provisional choice in code

2026-11-23, taken to start building; still open to change: The small and large lists live in the MCP server instructions in `src/AiTasks.Host/TaskTools.cs`, as guidance to Claude and not enforced by the server. Every commit carries the actor kind (person, claude, triage, sweep), the person id and an optional run id. There is no change feed, no undo and no way to hold a proposal yet.

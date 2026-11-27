# What a link holds

Type: grilling
Status: open
Blocked by: 06

## Question

What does a Link store for an email thread, a GitHub issue, a pull request and an open-ended "anything else", such that the sweep can read its state and a future app-held connection could resolve it without Claude? Settle identity, the cached display fields, and how a link's last-seen state is recorded.

## Provisional choice in code

2026-11-23, taken to start building; still open to change: A link holds kind (free text), URL, label, an optional external id, and a last-seen state with the time it was checked. See `Link` in `src/AiTasks.Core/Models.cs`.

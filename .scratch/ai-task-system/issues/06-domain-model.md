# What a task is: the domain model

Type: grilling
Status: open
Blocked by: 03

## Question

What exactly are Task, Area, Project, Tag and their states and fields? Settle lifecycle states, whether tasks nest, how time is modelled (due, scheduled, recurring), and what Claude may and may not change about each. Update GLOSSARY.md as terms resolve.

## Provisional choice in code

2026-11-23, taken to start building; still open to change: Task has the four VTODO states, a completed timestamp, an optional due date, notes, flat lowercase tags, one area and an optional project in that area. Tasks do not nest. No priority, recurrence or manual ordering yet. Deleting a project leaves its tasks loose in the area; deleting an area deletes its projects and tasks. See `src/AiTasks.Core/Models.cs`.

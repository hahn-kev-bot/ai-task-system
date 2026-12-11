using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SIL.Harmony.Changes;

namespace AiTasks.Core;

/// <summary>One commit as the person reads it: who, when, why, and one line per change.</summary>
public record ActivityItem(Guid Id, DateTimeOffset At, string Actor, string Author, string? Note, IReadOnlyList<string> Lines);

/// <summary>
/// Reads the change history back as sentences. Read-only: nothing here writes or undoes.
/// Names come from the current state, so a task renamed later shows its current title.
/// </summary>
public class ActivityFeed(TasksDbContext db, Board board)
{
    public async Task<List<ActivityItem>> Recent(int limit = 60)
    {
        var commits = await db.Commits.AsNoTracking().Include(c => c.ChangeEntities)
            .OrderByDescending(c => c.HybridDateTime.DateTime).ThenByDescending(c => c.HybridDateTime.Counter)
            .Take(Math.Clamp(limit, 1, 200)).ToListAsync();

        var tasks = (await board.Tasks(includeClosed: true)).ToDictionary(t => t.Id);
        var projects = (await board.Projects()).ToDictionary(p => p.Id);
        var areas = (await board.Areas()).ToDictionary(a => a.Id);
        var links = (await board.Links()).ToDictionary(l => l.Id);

        string Task(Guid id) => tasks.TryGetValue(id, out var t) ? Quote(t.Title) : "a task";
        string Project(Guid id) => projects.TryGetValue(id, out var p) ? p.Name : "a project";
        string Area(Guid id) => areas.TryGetValue(id, out var a) ? a.Name : "an area";
        string LinkOwner(Guid id) => links.TryGetValue(id, out var l)
            ? l.TaskId is { } t ? Task(t) : l.ProjectId is { } p ? Project(p) : "something" : "something";

        string? Describe(IChange change) => change switch
        {
            CreateTaskChange c => $"Added {Quote(c.Title)}"
                + (c.ProjectId is { } p ? $" to {Project(p)}" : $" to {Area(c.AreaId)}")
                + (c.Due is { } d ? $", due {Day(d)}" : ""),
            SetTaskTitleChange c => $"Renamed a task to {Quote(c.Title)}",
            SetTaskNotesChange c => string.IsNullOrWhiteSpace(c.Notes) ? $"Cleared the notes on {Task(c.EntityId)}" : $"Updated the notes on {Task(c.EntityId)}",
            SetTaskStateChange c => c.State switch
            {
                TaskState.Completed => $"Checked off {Task(c.EntityId)}",
                TaskState.Cancelled => $"Cancelled {Task(c.EntityId)}",
                TaskState.InProgress => $"Started {Task(c.EntityId)}",
                _ => $"Reopened {Task(c.EntityId)}",
            },
            SetTaskDueChange c => c.Due is { } d ? $"Set {Task(c.EntityId)} due {Day(d)}" : $"Cleared the due date on {Task(c.EntityId)}",
            MoveTaskChange c => $"Moved {Task(c.EntityId)} to {(c.ProjectId is { } p ? Project(p) : Area(c.AreaId))}",
            AddTaskTagChange c => $"Tagged {Task(c.EntityId)} {c.Tag}",
            RemoveTaskTagChange c => $"Removed the tag {c.Tag} from {Task(c.EntityId)}",
            // An import labels the link with the task's own title; then say where it lives instead.
            CreateLinkChange c => tasks.TryGetValue(c.TaskId, out var lt) && lt.Title == c.Label
                ? $"Linked {Task(c.TaskId)} to its {Place(c.Kind)}"
                : $"Linked {Quote(c.Label)} to {Task(c.TaskId)}",
            CreateProjectLinkChange c => $"Linked {Quote(c.Label)} to {Project(c.ProjectId)}",
            SetLinkStateChange c => $"Marked a link on {LinkOwner(c.EntityId)} {c.State}",
            CaptureChange c => $"Captured {Quote(c.Text)}",
            MarkTriagedChange => "Sorted a capture out of the inbox",
            CreateProjectChange c => $"Created the project {c.Name} in {Area(c.AreaId)}",
            RenameProjectChange c => $"Renamed a project to {c.Name}",
            SetProjectWorkflowChange c => c.Workflow is null ? $"Took {Project(c.EntityId)} off its workflow"
                : $"Put {Project(c.EntityId)} on the {c.Workflow} workflow" + (c.Stage is null ? "" : $", at {c.Stage}"),
            SetProjectStageChange c => $"Moved {Project(c.EntityId)} to {c.Stage}",
            SetProjectClientChange c => c.Client is null ? $"Cleared the client on {Project(c.EntityId)}" : $"Set the client of {Project(c.EntityId)} to {c.Client}",
            CreateAreaChange c => $"Created the area {c.Name}",
            RenameAreaChange c => $"Renamed an area to {c.Name}",
            DeleteChange<TaskItem> c => $"Deleted {Task(c.EntityId)}",
            DeleteChange<Project> c => $"Deleted the project {Project(c.EntityId)}",
            DeleteChange<Link> => "Removed a link",
            DeleteChange<InboxEntry> => "Removed a capture",
            DeleteChange<Area> c => $"Deleted the area {Area(c.EntityId)}",
            _ => null,
        };

        return [.. commits.Select(c => new ActivityItem(
            c.Id, c.DateTime, c.Metadata["actor"] ?? "person", c.Metadata.AuthorName ?? "", c.Metadata["note"],
            [.. c.ChangeEntities.OrderBy(e => e.Index).Select(e => Describe(e.Change)).OfType<string>()]))
            .Where(i => i.Lines.Count > 0)];
    }

    private static string Quote(string text)
    {
        var one = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return "“" + (one.Length > 140 ? one[..137] + "…" : one) + "”";
    }

    private static string Place(string kind) => kind switch
    {
        "google-task" => "Google Task",
        "email" => "email",
        "keep-note" => "Keep note",
        "github-issue" => "GitHub issue",
        "github-pr" => "pull request",
        _ => "link",
    };

    private static string Day(DateOnly d) => d.ToString("ddd d MMM", CultureInfo.InvariantCulture);
}

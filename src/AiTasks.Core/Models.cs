using SIL.Harmony.Core;
using SIL.Harmony.Entities;

namespace AiTasks.Core;

/// <summary>The four states of an iCalendar VTODO, so export stays lossless.</summary>
public enum TaskState
{
    NeedsAction,
    InProgress,
    Completed,
    Cancelled,
}

public class Area : IObjectBase<Area>
{
    public Guid Id { get; init; }
    public required string Name { get; set; }
    public double Order { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }

    public Guid[] GetReferences() => [];
    public void RemoveReference(Guid id, CommitBase commit) { }
    public IObjectBase Copy() => new Area { Id = Id, Name = Name, Order = Order, DeletedAt = DeletedAt };
}

public class Project : IObjectBase<Project>
{
    public Guid Id { get; init; }
    public required Guid AreaId { get; init; }
    public required string Name { get; set; }
    /// <summary>The workflow it follows, such as "consulting", or null for a plain list of tasks.</summary>
    public string? Workflow { get; set; }
    /// <summary>Where it is in its workflow: one of the workflow's stage names.</summary>
    public string? Stage { get; set; }
    public DateTimeOffset? StageSince { get; set; }
    /// <summary>Who the work is for, as the person would say it.</summary>
    public string? Client { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }

    public Guid[] GetReferences() => [AreaId];

    public void RemoveReference(Guid id, CommitBase commit)
    {
        if (id == AreaId) DeletedAt = commit.DateTime;
    }

    public IObjectBase Copy() => new Project
    {
        Id = Id, AreaId = AreaId, Name = Name, Workflow = Workflow, Stage = Stage, StageSince = StageSince,
        Client = Client, DeletedAt = DeletedAt,
    };
}

/// <summary>A Task in the glossary. Named TaskItem only because Task is taken in .NET.</summary>
public class TaskItem : IObjectBase<TaskItem>
{
    public Guid Id { get; init; }
    public required string Title { get; set; }
    public string? Notes { get; set; }
    public TaskState State { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateOnly? Due { get; set; }
    public required Guid AreaId { get; set; }
    public Guid? ProjectId { get; set; }
    public List<string> Tags { get; set; } = [];
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? DeletedAt { get; set; }

    public Guid[] GetReferences() => ProjectId is { } p ? [AreaId, p] : [AreaId];

    /// <summary>Losing its project leaves a task loose in the area; losing its area deletes it.</summary>
    public void RemoveReference(Guid id, CommitBase commit)
    {
        if (id == ProjectId) ProjectId = null;
        if (id == AreaId) DeletedAt = commit.DateTime;
    }

    public IObjectBase Copy() => new TaskItem
    {
        Id = Id, Title = Title, Notes = Notes, State = State, CompletedAt = CompletedAt, Due = Due,
        AreaId = AreaId, ProjectId = ProjectId, Tags = [.. Tags], CreatedAt = CreatedAt, DeletedAt = DeletedAt,
    };
}

/// <summary>
/// A reference to something that lives elsewhere. Holds where it is and what it is called, never a copy.
/// Belongs to a task, or to a project as a whole (its Drive folder, its proposal): exactly one of the two.
/// </summary>
public class Link : IObjectBase<Link>
{
    public Guid Id { get; init; }
    public Guid? TaskId { get; init; }
    public Guid? ProjectId { get; init; }
    /// <summary>Free text so new kinds need no release: "email", "github-issue", "github-pr", "url", ...</summary>
    public required string Kind { get; init; }
    public required string Url { get; init; }
    public required string Label { get; set; }
    /// <summary>The id the other system uses, for resolving without the URL (a Gmail thread id, "owner/repo#12").</summary>
    public string? ExternalId { get; init; }
    /// <summary>What the linked thing looked like when last checked: "open", "merged", "closed", "replied", ...</summary>
    public string? State { get; set; }
    public DateTimeOffset? StateCheckedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }

    public Guid[] GetReferences() => TaskId is { } t ? [t] : ProjectId is { } p ? [p] : [];

    public void RemoveReference(Guid id, CommitBase commit)
    {
        if (id == TaskId || id == ProjectId) DeletedAt = commit.DateTime;
    }

    public IObjectBase Copy() => new Link
    {
        Id = Id, TaskId = TaskId, ProjectId = ProjectId, Kind = Kind, Url = Url, Label = Label, ExternalId = ExternalId,
        State = State, StateCheckedAt = StateCheckedAt, DeletedAt = DeletedAt,
    };
}

/// <summary>Captured text, exactly as the person wrote it, waiting for triage.</summary>
public class InboxEntry : IObjectBase<InboxEntry>
{
    public Guid Id { get; init; }
    public required string Text { get; init; }
    public required string Source { get; init; }
    public DateTimeOffset CapturedAt { get; init; }
    public DateTimeOffset? TriagedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }

    public Guid[] GetReferences() => [];
    public void RemoveReference(Guid id, CommitBase commit) { }

    public IObjectBase Copy() => new InboxEntry
    {
        Id = Id, Text = Text, Source = Source, CapturedAt = CapturedAt, TriagedAt = TriagedAt, DeletedAt = DeletedAt,
    };
}

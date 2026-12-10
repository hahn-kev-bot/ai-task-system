using SIL.Harmony;
using SIL.Harmony.Changes;
using SIL.Harmony.Core;
using SIL.Harmony.Entities;

namespace AiTasks.Core;

// One change type per intent. Two edits to different fields of a task both survive a merge
// because they are different change types; two edits to the same field leave the later one.
// Changes are stored forever: add new types instead of altering these.

public class CreateAreaChange(Guid entityId) : CreateChange<Area>(entityId), ISelfNamedType<CreateAreaChange>
{
    public required string Name { get; init; }
    public double Order { get; init; }

    public override ValueTask<Area> NewEntity(Commit commit, IChangeContext context) =>
        new(new Area { Id = EntityId, Name = Name, Order = Order });
}

public class RenameAreaChange(Guid entityId) : EditChange<Area>(entityId), ISelfNamedType<RenameAreaChange>
{
    public required string Name { get; init; }

    public override ValueTask ApplyChange(Area entity, IChangeContext context)
    {
        entity.Name = Name;
        return ValueTask.CompletedTask;
    }
}

public class CreateProjectChange(Guid entityId) : CreateChange<Project>(entityId), ISelfNamedType<CreateProjectChange>
{
    public required Guid AreaId { get; init; }
    public required string Name { get; init; }

    public override async ValueTask<Project> NewEntity(Commit commit, IChangeContext context) => new()
    {
        Id = EntityId, AreaId = AreaId, Name = Name,
        DeletedAt = await context.IsObjectDeleted(AreaId) ? commit.DateTime : null,
    };
}

public class RenameProjectChange(Guid entityId) : EditChange<Project>(entityId), ISelfNamedType<RenameProjectChange>
{
    public required string Name { get; init; }

    public override ValueTask ApplyChange(Project entity, IChangeContext context)
    {
        entity.Name = Name;
        return ValueTask.CompletedTask;
    }
}

public class CreateTaskChange(Guid entityId) : CreateChange<TaskItem>(entityId), ISelfNamedType<CreateTaskChange>
{
    public required string Title { get; init; }
    public string? Notes { get; init; }
    public required Guid AreaId { get; init; }
    public Guid? ProjectId { get; init; }
    public DateOnly? Due { get; init; }
    public List<string> Tags { get; init; } = [];

    public override async ValueTask<TaskItem> NewEntity(Commit commit, IChangeContext context) => new()
    {
        Id = EntityId, Title = Title, Notes = Notes, AreaId = AreaId, Due = Due, Tags = [.. Tags],
        ProjectId = ProjectId is { } p && !await context.IsObjectDeleted(p) ? p : null,
        CreatedAt = commit.DateTime,
        DeletedAt = await context.IsObjectDeleted(AreaId) ? commit.DateTime : null,
    };
}

public class SetTaskTitleChange(Guid entityId) : EditChange<TaskItem>(entityId), ISelfNamedType<SetTaskTitleChange>
{
    public required string Title { get; init; }

    public override ValueTask ApplyChange(TaskItem entity, IChangeContext context)
    {
        entity.Title = Title;
        return ValueTask.CompletedTask;
    }
}

public class SetTaskNotesChange(Guid entityId) : EditChange<TaskItem>(entityId), ISelfNamedType<SetTaskNotesChange>
{
    public string? Notes { get; init; }

    public override ValueTask ApplyChange(TaskItem entity, IChangeContext context)
    {
        entity.Notes = Notes;
        return ValueTask.CompletedTask;
    }
}

public class SetTaskStateChange(Guid entityId) : EditChange<TaskItem>(entityId), ISelfNamedType<SetTaskStateChange>
{
    public required TaskState State { get; init; }

    public override ValueTask ApplyChange(TaskItem entity, IChangeContext context)
    {
        entity.State = State;
        entity.CompletedAt = State == TaskState.Completed ? context.Commit.DateTime : null;
        return ValueTask.CompletedTask;
    }
}

public class SetTaskDueChange(Guid entityId) : EditChange<TaskItem>(entityId), ISelfNamedType<SetTaskDueChange>
{
    public DateOnly? Due { get; init; }

    public override ValueTask ApplyChange(TaskItem entity, IChangeContext context)
    {
        entity.Due = Due;
        return ValueTask.CompletedTask;
    }
}

public class MoveTaskChange(Guid entityId) : EditChange<TaskItem>(entityId), ISelfNamedType<MoveTaskChange>
{
    public required Guid AreaId { get; init; }
    public Guid? ProjectId { get; init; }

    public override async ValueTask ApplyChange(TaskItem entity, IChangeContext context)
    {
        if (await context.IsObjectDeleted(AreaId)) return;
        entity.AreaId = AreaId;
        entity.ProjectId = ProjectId is { } p && !await context.IsObjectDeleted(p) ? p : null;
    }
}

public class AddTaskTagChange(Guid entityId) : EditChange<TaskItem>(entityId), ISelfNamedType<AddTaskTagChange>
{
    public required string Tag { get; init; }

    public override ValueTask ApplyChange(TaskItem entity, IChangeContext context)
    {
        if (!entity.Tags.Contains(Tag)) entity.Tags.Add(Tag);
        return ValueTask.CompletedTask;
    }
}

public class RemoveTaskTagChange(Guid entityId) : EditChange<TaskItem>(entityId), ISelfNamedType<RemoveTaskTagChange>
{
    public required string Tag { get; init; }

    public override ValueTask ApplyChange(TaskItem entity, IChangeContext context)
    {
        entity.Tags.Remove(Tag);
        return ValueTask.CompletedTask;
    }
}

public class CreateLinkChange(Guid entityId) : CreateChange<Link>(entityId), ISelfNamedType<CreateLinkChange>
{
    public required Guid TaskId { get; init; }
    public required string Kind { get; init; }
    public required string Url { get; init; }
    public required string Label { get; init; }
    public string? ExternalId { get; init; }

    public override async ValueTask<Link> NewEntity(Commit commit, IChangeContext context) => new()
    {
        Id = EntityId, TaskId = TaskId, Kind = Kind, Url = Url, Label = Label, ExternalId = ExternalId,
        DeletedAt = await context.IsObjectDeleted(TaskId) ? commit.DateTime : null,
    };
}

public class SetLinkStateChange(Guid entityId) : EditChange<Link>(entityId), ISelfNamedType<SetLinkStateChange>
{
    public required string State { get; init; }

    public override ValueTask ApplyChange(Link entity, IChangeContext context)
    {
        entity.State = State;
        entity.StateCheckedAt = context.Commit.DateTime;
        return ValueTask.CompletedTask;
    }
}

public class CaptureChange(Guid entityId) : CreateChange<InboxEntry>(entityId), ISelfNamedType<CaptureChange>
{
    public required string Text { get; init; }
    public required string Source { get; init; }

    public override ValueTask<InboxEntry> NewEntity(Commit commit, IChangeContext context) =>
        new(new InboxEntry { Id = EntityId, Text = Text, Source = Source, CapturedAt = commit.DateTime });
}

public class MarkTriagedChange(Guid entityId) : EditChange<InboxEntry>(entityId), ISelfNamedType<MarkTriagedChange>
{
    public override ValueTask ApplyChange(InboxEntry entity, IChangeContext context)
    {
        entity.TriagedAt ??= context.Commit.DateTime;
        return ValueTask.CompletedTask;
    }
}

// ---- model version 1: project workflows ----------------------------------------------

/// <summary>Puts a project on a workflow at a stage, or takes it off (both null).</summary>
public class SetProjectWorkflowChange(Guid entityId) : EditChange<Project>(entityId), ISelfNamedType<SetProjectWorkflowChange>
{
    public string? Workflow { get; init; }
    public string? Stage { get; init; }

    public override ValueTask ApplyChange(Project entity, IChangeContext context)
    {
        entity.Workflow = Workflow;
        entity.Stage = Workflow is null ? null : Stage;
        entity.StageSince = entity.Stage is null ? null : context.Commit.DateTime;
        return ValueTask.CompletedTask;
    }
}

public class SetProjectStageChange(Guid entityId) : EditChange<Project>(entityId), ISelfNamedType<SetProjectStageChange>
{
    public required string Stage { get; init; }

    public override ValueTask ApplyChange(Project entity, IChangeContext context)
    {
        if (entity.Workflow is null || entity.Stage == Stage) return ValueTask.CompletedTask;
        entity.Stage = Stage;
        entity.StageSince = context.Commit.DateTime;
        return ValueTask.CompletedTask;
    }
}

public class SetProjectClientChange(Guid entityId) : EditChange<Project>(entityId), ISelfNamedType<SetProjectClientChange>
{
    public string? Client { get; init; }

    public override ValueTask ApplyChange(Project entity, IChangeContext context)
    {
        entity.Client = Client;
        return ValueTask.CompletedTask;
    }
}

public class CreateProjectLinkChange(Guid entityId) : CreateChange<Link>(entityId), ISelfNamedType<CreateProjectLinkChange>
{
    public required Guid ProjectId { get; init; }
    public required string Kind { get; init; }
    public required string Url { get; init; }
    public required string Label { get; init; }
    public string? ExternalId { get; init; }

    public override async ValueTask<Link> NewEntity(Commit commit, IChangeContext context) => new()
    {
        Id = EntityId, ProjectId = ProjectId, Kind = Kind, Url = Url, Label = Label, ExternalId = ExternalId,
        DeletedAt = await context.IsObjectDeleted(ProjectId) ? commit.DateTime : null,
    };
}

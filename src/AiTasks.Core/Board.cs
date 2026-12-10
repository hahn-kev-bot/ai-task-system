using SIL.Harmony;
using SIL.Harmony.Changes;
using SIL.Harmony.Core;

namespace AiTasks.Core;

public enum ActorKind
{
    /// <summary>The person, through the UI.</summary>
    Person,
    /// <summary>Claude in a chat the person is driving.</summary>
    Claude,
    /// <summary>Claude turning inbox entries into tasks, unattended.</summary>
    Triage,
    /// <summary>Claude's scheduled sweep, unattended.</summary>
    Sweep,
}

/// <summary>Who or what is making a change, and optionally why. Stamped on every commit.</summary>
public record Actor(ActorKind Kind, string PersonId, string? Run = null)
{
    /// <summary>Why this change was made, in a sentence, for whoever reads the history later.</summary>
    public string? Note { get; init; }
}

public record TaskPatch
{
    public string? Title { get; init; }
    /// <summary>Empty string clears the notes.</summary>
    public string? Notes { get; init; }
    public TaskState? State { get; init; }
    public DateOnly? Due { get; init; }
    public bool ClearDue { get; init; }
    public Guid? AreaId { get; init; }
    /// <summary>Guid.Empty moves the task out of any project.</summary>
    public Guid? ProjectId { get; init; }
    public IReadOnlyList<string> AddTags { get; init; } = [];
    public IReadOnlyList<string> RemoveTags { get; init; } = [];
}

public class BoardException(string message) : Exception(message);

/// <summary>Raised after every local write, so whoever syncs can do it promptly instead of on the next tick.</summary>
public class ChangeSignal
{
    private readonly SemaphoreSlim _pending = new(0, 1);

    public void Raise()
    {
        lock (_pending)
        {
            if (_pending.CurrentCount == 0) _pending.Release();
        }
    }

    /// <summary>Returns when a write has happened or the timeout passes, whichever is first.</summary>
    public async Task Wait(TimeSpan timeout, CancellationToken cancel) => await _pending.WaitAsync(timeout, cancel);
}

/// <summary>
/// The only way to read or change tasks. Every write goes through <see cref="Commit"/>,
/// which refuses to write without an actor: one action by one actor is one commit.
/// </summary>
public class Board(DataModel dataModel, ChangeSignal signal, Workflows workflows)
{
    private const string ClientIdKey = "aitasks:clientId";
    private Guid? _clientId;

    /// <summary>Stable per database file, kept in Harmony's unsynced local state.</summary>
    private async Task<Guid> ClientId()
    {
        if (_clientId is { } known) return known;
        var stored = await dataModel.GetLocalState<string>(ClientIdKey);
        if (stored is null)
        {
            stored = Guid.NewGuid().ToString();
            await dataModel.SetLocalState(ClientIdKey, stored);
        }
        return (_clientId = Guid.Parse(stored)).Value;
    }

    private async Task Commit(Actor actor, params IChange[] changes)
    {
        if (changes.Length == 0) return;
        if (string.IsNullOrWhiteSpace(actor.PersonId)) throw new BoardException("A change needs a person id.");
        var metadata = new CommitMetadata { AuthorId = actor.PersonId, AuthorName = actor.PersonId };
        metadata["actor"] = actor.Kind.ToString().ToLowerInvariant();
        if (actor.Run is not null) metadata["run"] = actor.Run;
        if (!string.IsNullOrWhiteSpace(actor.Note)) metadata["note"] = actor.Note.Trim();
        await dataModel.AddChanges(await ClientId(), changes, metadata);
        signal.Raise();
    }

    // ---- reads ------------------------------------------------------------------

    public async Task<List<Area>> Areas() =>
        await dataModel.QueryLatest<Area>(q => q.OrderBy(a => a.Order).ThenBy(a => a.Name)).ToListAsync();

    public async Task<List<Project>> Projects() =>
        await dataModel.QueryLatest<Project>(q => q.OrderBy(p => p.Name)).ToListAsync();

    public async Task<List<TaskItem>> Tasks(bool includeClosed = false)
    {
        var tasks = await dataModel.QueryLatest<TaskItem>(q => includeClosed
            ? q
            : q.Where(t => t.State == TaskState.NeedsAction || t.State == TaskState.InProgress)).ToListAsync();
        return [.. tasks.OrderBy(t => t.Due ?? DateOnly.MaxValue).ThenBy(t => t.CreatedAt)];
    }

    public async Task<List<Link>> Links() => await dataModel.QueryLatest<Link>().ToListAsync();

    /// <summary>Links carrying any of these external ids: how an import tells what it already brought in.</summary>
    public async Task<List<Link>> LinksByExternalId(IReadOnlyCollection<string> externalIds) =>
        await dataModel.QueryLatest<Link>(q => q.Where(l => l.ExternalId != null && externalIds.Contains(l.ExternalId))).ToListAsync();

    public async Task<List<InboxEntry>> Inbox(bool includeTriaged = false)
    {
        var entries = await dataModel.QueryLatest<InboxEntry>(q => includeTriaged ? q : q.Where(e => e.TriagedAt == null))
            .ToListAsync();
        return [.. entries.OrderBy(e => e.CapturedAt)];
    }

    public async Task<TaskItem> RequireTask(Guid id) =>
        await Live<TaskItem>(id) ?? throw new BoardException($"No task with id {id}.");

    private async Task<T?> Live<T>(Guid id) where T : class, IObjectBase =>
        await dataModel.GetLatest<T>(id) is { DeletedAt: null } found ? found : null;

    private async Task<T> Require<T>(Guid id, string what) where T : class, IObjectBase =>
        await Live<T>(id) ?? throw new BoardException($"No {what} with id {id}.");

    // ---- areas and projects --------------------------------------------------------

    public async Task<Area> CreateArea(Actor actor, string name)
    {
        name = Clean(name, "An area name");
        var areas = await Areas();
        if (areas.Any(a => Same(a.Name, name))) throw new BoardException($"There is already an area named {name}.");
        var id = Guid.NewGuid();
        await Commit(actor, new CreateAreaChange(id) { Name = name, Order = areas.Count == 0 ? 1 : areas.Max(a => a.Order) + 1 });
        return (await dataModel.GetLatest<Area>(id))!;
    }

    public async Task RenameArea(Actor actor, Guid id, string name)
    {
        await Require<Area>(id, "area");
        await Commit(actor, new RenameAreaChange(id) { Name = Clean(name, "An area name") });
    }

    /// <summary>Deletes the area with every project and task in it.</summary>
    public async Task DeleteArea(Actor actor, Guid id)
    {
        await Require<Area>(id, "area");
        await Commit(actor, new DeleteChange<Area>(id));
    }

    public async Task<Project> CreateProject(Actor actor, Guid areaId, string name)
    {
        name = Clean(name, "A project name");
        await Require<Area>(areaId, "area");
        if ((await Projects()).Any(p => p.AreaId == areaId && Same(p.Name, name)))
            throw new BoardException($"That area already has a project named {name}.");
        var id = Guid.NewGuid();
        await Commit(actor, new CreateProjectChange(id) { AreaId = areaId, Name = name });
        return (await dataModel.GetLatest<Project>(id))!;
    }

    public async Task RenameProject(Actor actor, Guid id, string name)
    {
        await Require<Project>(id, "project");
        await Commit(actor, new RenameProjectChange(id) { Name = Clean(name, "A project name") });
    }

    /// <summary>Deletes the project. Its tasks stay, loose in the area.</summary>
    public async Task DeleteProject(Actor actor, Guid id)
    {
        await Require<Project>(id, "project");
        await Commit(actor, new DeleteChange<Project>(id));
    }

    // ---- project workflows ------------------------------------------------------------

    /// <summary>Puts a project on a workflow, at its first stage unless another is named. Null takes it off.</summary>
    public async Task<Project> SetProjectWorkflow(Actor actor, Guid id, string? workflow, string? stage = null)
    {
        await Require<Project>(id, "project");
        if (string.IsNullOrWhiteSpace(workflow))
        {
            await Commit(actor, new SetProjectWorkflowChange(id));
            return (await dataModel.GetLatest<Project>(id))!;
        }
        var flow = RequireWorkflow(workflow);
        var target = stage is null ? flow.Stages.FirstOrDefault() : RequireStage(flow, stage);
        await Commit(actor, new SetProjectWorkflowChange(id) { Workflow = flow.Name, Stage = target?.Name });
        return (await dataModel.GetLatest<Project>(id))!;
    }

    public async Task<Project> SetProjectStage(Actor actor, Guid id, string stage)
    {
        var project = await Require<Project>(id, "project");
        if (project.Workflow is null) throw new BoardException("That project follows no workflow. Set one first.");
        var target = RequireStage(RequireWorkflow(project.Workflow), stage);
        await Commit(actor, new SetProjectStageChange(id) { Stage = target.Name });
        return (await dataModel.GetLatest<Project>(id))!;
    }

    public async Task<Project> SetProjectClient(Actor actor, Guid id, string? client)
    {
        var project = await Require<Project>(id, "project");
        if (Blank(client) != project.Client) await Commit(actor, new SetProjectClientChange(id) { Client = Blank(client) });
        return (await dataModel.GetLatest<Project>(id))!;
    }

    public Workflow RequireWorkflow(string name) => workflows.Find(name.Trim())
        ?? throw new BoardException($"No workflow named {name}. Known: {string.Join(", ", workflows.All.Select(w => w.Name))}.");

    private static WorkflowStage RequireStage(Workflow flow, string stage) => flow.Stage(stage.Trim())
        ?? throw new BoardException($"The {flow.Name} workflow has no stage {stage}. Stages: {string.Join(", ", flow.Stages.Select(s => s.Name))}.");

    // ---- tasks -------------------------------------------------------------------

    public async Task<TaskItem> AddTask(Actor actor, string title, Guid areaId, Guid? projectId = null,
        string? notes = null, DateOnly? due = null, IEnumerable<string>? tags = null)
    {
        await Require<Area>(areaId, "area");
        if (projectId is { } p) await RequireProjectIn(p, areaId);
        var id = Guid.NewGuid();
        await Commit(actor, new CreateTaskChange(id)
        {
            Title = Clean(title, "A task title"), Notes = Blank(notes), AreaId = areaId, ProjectId = projectId,
            Due = due, Tags = CleanTags(tags),
        });
        return (await dataModel.GetLatest<TaskItem>(id))!;
    }

    /// <summary>Applies every field of the patch as one commit.</summary>
    public async Task<TaskItem> UpdateTask(Actor actor, Guid id, TaskPatch patch)
    {
        var task = await RequireTask(id);
        var changes = new List<IChange>();

        if (patch.Title is not null && patch.Title != task.Title)
            changes.Add(new SetTaskTitleChange(id) { Title = Clean(patch.Title, "A task title") });
        if (patch.Notes is not null && Blank(patch.Notes) != task.Notes)
            changes.Add(new SetTaskNotesChange(id) { Notes = Blank(patch.Notes) });
        if (patch.State is { } state && state != task.State)
            changes.Add(new SetTaskStateChange(id) { State = state });
        if (patch.ClearDue && task.Due is not null) changes.Add(new SetTaskDueChange(id) { Due = null });
        else if (patch.Due is { } due && due != task.Due) changes.Add(new SetTaskDueChange(id) { Due = due });

        if (patch.AreaId is not null || patch.ProjectId is not null)
        {
            var projectId = patch.ProjectId is { } p ? (p == Guid.Empty ? null : (Guid?)p) : task.ProjectId;
            var areaId = patch.AreaId ?? task.AreaId;
            if (projectId is { } target)
            {
                var project = await Require<Project>(target, "project");
                // Naming only a project moves the task to that project's area. Changing only the area drops the project.
                if (patch.AreaId is null) areaId = project.AreaId;
                else if (patch.ProjectId is null && project.AreaId != areaId) projectId = null;
                else if (project.AreaId != areaId) throw new BoardException("That project is in a different area.");
            }
            await Require<Area>(areaId, "area");
            if (areaId != task.AreaId || projectId != task.ProjectId)
                changes.Add(new MoveTaskChange(id) { AreaId = areaId, ProjectId = projectId });
        }

        changes.AddRange(CleanTags(patch.AddTags).Where(t => !task.Tags.Contains(t))
            .Select(t => new AddTaskTagChange(id) { Tag = t }));
        changes.AddRange(CleanTags(patch.RemoveTags).Where(task.Tags.Contains)
            .Select(t => new RemoveTaskTagChange(id) { Tag = t }));

        await Commit(actor, [.. changes]);
        return await RequireTask(id);
    }

    public async Task DeleteTask(Actor actor, Guid id)
    {
        await RequireTask(id);
        await Commit(actor, new DeleteChange<TaskItem>(id));
    }

    // ---- links ---------------------------------------------------------------------

    public async Task<Link> AddLink(Actor actor, Guid taskId, string kind, string url, string label, string? externalId = null)
    {
        await RequireTask(taskId);
        if (!Uri.TryCreate(url, UriKind.Absolute, out _)) throw new BoardException("A link needs an absolute URL.");
        var id = Guid.NewGuid();
        await Commit(actor, new CreateLinkChange(id)
        {
            TaskId = taskId, Kind = Clean(kind, "A link kind").ToLowerInvariant(), Url = url,
            Label = Clean(label, "A link label"), ExternalId = Blank(externalId),
        });
        return (await dataModel.GetLatest<Link>(id))!;
    }

    /// <summary>Links a whole project, not one of its tasks, to something: its Drive folder, its proposal.</summary>
    public async Task<Link> AddProjectLink(Actor actor, Guid projectId, string kind, string url, string label, string? externalId = null)
    {
        await Require<Project>(projectId, "project");
        if (!Uri.TryCreate(url, UriKind.Absolute, out _)) throw new BoardException("A link needs an absolute URL.");
        var id = Guid.NewGuid();
        await Commit(actor, new CreateProjectLinkChange(id)
        {
            ProjectId = projectId, Kind = Clean(kind, "A link kind").ToLowerInvariant(), Url = url,
            Label = Clean(label, "A link label"), ExternalId = Blank(externalId),
        });
        return (await dataModel.GetLatest<Link>(id))!;
    }

    /// <summary>Records what the linked thing looked like just now.</summary>
    public async Task SetLinkState(Actor actor, Guid linkId, string state)
    {
        await Require<Link>(linkId, "link");
        await Commit(actor, new SetLinkStateChange(linkId) { State = Clean(state, "A link state").ToLowerInvariant() });
    }

    public async Task DeleteLink(Actor actor, Guid linkId)
    {
        await Require<Link>(linkId, "link");
        await Commit(actor, new DeleteChange<Link>(linkId));
    }

    // ---- inbox ---------------------------------------------------------------------

    public async Task<InboxEntry> Capture(Actor actor, string text, string source)
    {
        var id = Guid.NewGuid();
        await Commit(actor, new CaptureChange(id) { Text = Clean(text, "Captured text", 20_000), Source = source });
        return (await dataModel.GetLatest<InboxEntry>(id))!;
    }

    public async Task MarkTriaged(Actor actor, Guid entryId)
    {
        await Require<InboxEntry>(entryId, "inbox entry");
        await Commit(actor, new MarkTriagedChange(entryId));
    }

    // ---- helpers -------------------------------------------------------------------

    private async Task RequireProjectIn(Guid projectId, Guid areaId)
    {
        var project = await Require<Project>(projectId, "project");
        if (project.AreaId != areaId) throw new BoardException("That project is in a different area.");
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static string Clean(string? value, string what, int max = 500)
    {
        var trimmed = value?.Trim() ?? "";
        if (trimmed.Length == 0) throw new BoardException($"{what} cannot be empty.");
        if (trimmed.Length > max) throw new BoardException($"{what} cannot be longer than {max} characters.");
        return trimmed;
    }

    private static List<string> CleanTags(IEnumerable<string>? tags) =>
        [.. (tags ?? []).Select(t => t.Trim().TrimStart('#').ToLowerInvariant()).Where(t => t.Length > 0).Distinct()];
}

using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using AiTasks.Core;
using ModelContextProtocol.Server;

namespace AiTasks.Host;

/// <summary>What Claude can do to the board. Every tool is one commit attributed to Claude.</summary>
[McpServerToolType]
public class TaskTools(Board board, Workflows workflows, ImportSources sources, PersonId person, IHttpContextAccessor http)
{
    public const string Instructions = """
        This is the person's task system. You are its main editor: they talk, you keep it organised.

        Structure: Area (Home, Work, ...) > Project > Task, plus free tags. Areas belong to the person.
        Projects and tags are yours to shape.

        Do freely, without asking: add tasks, retitle, add notes, set due dates, tag, move tasks between
        projects, create and rename projects, add links, mark inbox entries triaged.
        Ask first: deleting anything, completing or cancelling a task the person did not say is done,
        creating, renaming or deleting an area, merging projects.

        A link points at something that lives elsewhere (an email thread, a GitHub issue or pull request,
        any URL). Store where it is and what it is called, never its content.

        The inbox holds text the person captured without deciding anything. To triage an entry, turn it
        into tasks or changes to existing tasks, then mark it triaged. Leave an entry you cannot make sense of.

        A project may follow a workflow (see list_workflows), such as consulting for a client engagement.
        Then it has a stage, and the workflow's markdown says what each stage holds, which tasks to add on
        entering it, and what moves it on. Follow it. Things that belong to the whole project rather than
        one task (its Drive folder, a proposal, the thread that started it) are project links.

        Call board_overview first in a conversation to learn the area and project names and ids.
        """;

    /// <summary>
    /// Chats are "claude". Unattended runs say what they are with the X-AiTasks-Actor header
    /// (triage or sweep) and may name the run with X-AiTasks-Run.
    /// </summary>
    private Actor Actor
    {
        get
        {
            var headers = http.HttpContext?.Request.Headers;
            var kind = headers?["X-AiTasks-Actor"].ToString().ToLowerInvariant() switch
            {
                "triage" => ActorKind.Triage,
                "sweep" => ActorKind.Sweep,
                _ => ActorKind.Claude,
            };
            var run = headers?["X-AiTasks-Run"].ToString();
            return new Actor(kind, person.Value, string.IsNullOrEmpty(run) ? null : run);
        }
    }

    [McpServerTool(Name = "board_overview", ReadOnly = true)]
    [Description("Areas and projects with their ids and open task counts, plus how many inbox entries wait for triage.")]
    public Task<string> Overview() => Run(async () =>
    {
        var (areas, projects, tasks) = (await board.Areas(), await board.Projects(), await board.Tasks());
        return new
        {
            areas = areas.Select(a => new
            {
                a.Id, a.Name,
                openTasks = tasks.Count(t => t.AreaId == a.Id),
                looseTasks = tasks.Count(t => t.AreaId == a.Id && t.ProjectId is null),
                projects = projects.Where(p => p.AreaId == a.Id).Select(p => new
                {
                    p.Id, p.Name, p.Client, p.Workflow, p.Stage,
                    daysInStage = p.StageSince is { } since ? (int?)(DateTimeOffset.UtcNow - since).TotalDays : null,
                    openTasks = tasks.Count(t => t.ProjectId == p.Id),
                }),
            }),
            tags = tasks.SelectMany(t => t.Tags).Distinct().Order(),
            inboxWaiting = (await board.Inbox()).Count,
        };
    });

    [McpServerTool(Name = "list_tasks", ReadOnly = true)]
    [Description("List tasks with their links. Open tasks only unless includeClosed is true. All filters are optional.")]
    public Task<string> ListTasks(
        [Description("Area id")] Guid? areaId = null,
        [Description("Project id")] Guid? projectId = null,
        [Description("Only tasks carrying this tag")] string? tag = null,
        [Description("Only tasks whose title or notes contain this text")] string? search = null,
        [Description("Also return completed and cancelled tasks")] bool includeClosed = false) => Run(async () =>
    {
        var links = (await board.Links()).ToLookup(l => l.TaskId);
        var tasks = (await board.Tasks(includeClosed)).Where(t =>
            (areaId is null || t.AreaId == areaId) &&
            (projectId is null || t.ProjectId == projectId) &&
            (tag is null || t.Tags.Contains(tag.Trim().TrimStart('#').ToLowerInvariant())) &&
            (search is null || t.Title.Contains(search, StringComparison.OrdinalIgnoreCase)
                            || (t.Notes?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)));
        return tasks.Select(t => View(t, links[t.Id]));
    });

    [McpServerTool(Name = "add_task")]
    [Description("Add a task to an area, optionally inside a project of that area.")]
    public Task<string> AddTask(
        [Description("Short imperative title")] string title,
        [Description("Area id")] Guid areaId,
        [Description("Project id, in the same area")] Guid? projectId = null,
        string? notes = null,
        [Description("Due date as yyyy-MM-dd")] string? due = null,
        string[]? tags = null) => Run(async () =>
        View(await board.AddTask(Actor, title, areaId, projectId, notes, ParseDate(due), tags), []));

    [McpServerTool(Name = "update_task")]
    [Description("Change a task. Only the arguments you pass are changed. Naming only a project moves the task to that project's area.")]
    public Task<string> UpdateTask(
        [Description("Task id")] Guid taskId,
        string? title = null,
        [Description("New notes; an empty string clears them")] string? notes = null,
        [Description("needsAction, inProgress, completed or cancelled")] string? state = null,
        [Description("Due date as yyyy-MM-dd; an empty string clears it")] string? due = null,
        [Description("Move to this area")] Guid? areaId = null,
        [Description("Move to this project; pass 00000000-0000-0000-0000-000000000000 to take it out of its project")] Guid? projectId = null,
        string[]? addTags = null,
        string[]? removeTags = null) => Run(async () =>
    {
        TaskState? parsed = state is null ? null
            : Enum.TryParse<TaskState>(state, ignoreCase: true, out var s) ? s
            : throw new BoardException("state must be needsAction, inProgress, completed or cancelled.");
        var task = await board.UpdateTask(Actor, taskId, new TaskPatch
        {
            Title = title, Notes = notes, State = parsed, Due = ParseDate(due), ClearDue = due == "",
            AreaId = areaId, ProjectId = projectId, AddTags = addTags ?? [], RemoveTags = removeTags ?? [],
        });
        return View(task, (await board.Links()).Where(l => l.TaskId == taskId));
    });

    [McpServerTool(Name = "delete_task", Destructive = true)]
    [Description("Delete a task and its links. Ask the person first. To close a task that is done, set its state to completed instead.")]
    public Task<string> DeleteTask([Description("Task id")] Guid taskId) => Run(async () =>
    {
        await board.DeleteTask(Actor, taskId);
        return new { deleted = taskId };
    });

    [McpServerTool(Name = "create_project")]
    [Description("Create a project inside an area.")]
    public Task<string> CreateProject([Description("Area id")] Guid areaId, string name) => Run(async () =>
    {
        var p = await board.CreateProject(Actor, areaId, name);
        return new { p.Id, p.Name, p.AreaId };
    });

    [McpServerTool(Name = "rename_project")]
    [Description("Rename a project.")]
    public Task<string> RenameProject([Description("Project id")] Guid projectId, string name) => Run(async () =>
    {
        await board.RenameProject(Actor, projectId, name);
        return new { renamed = projectId, name };
    });

    [McpServerTool(Name = "delete_project", Destructive = true)]
    [Description("Delete a project. Its tasks stay, loose in the area. Ask the person first.")]
    public Task<string> DeleteProject([Description("Project id")] Guid projectId) => Run(async () =>
    {
        await board.DeleteProject(Actor, projectId);
        return new { deleted = projectId };
    });

    [McpServerTool(Name = "list_workflows", ReadOnly = true)]
    [Description("The workflows a project can follow, with their stages in order.")]
    public Task<string> ListWorkflows() => Run(() => Task.FromResult(workflows.All.Select(w => new
    {
        w.Name, stages = w.Stages.Select(s => s.Final ? s.Name + " (final)" : s.Name),
    })));

    [McpServerTool(Name = "get_workflow", ReadOnly = true)]
    [Description("A workflow's full text: how to run it, and each stage's checklist and exit signal.")]
    public Task<string> GetWorkflow(string name) => Run(() => Task.FromResult(board.RequireWorkflow(name).Text));

    [McpServerTool(Name = "project_details", ReadOnly = true)]
    [Description("One project: client, workflow and stage with that stage's instructions, its project links and its open tasks.")]
    public Task<string> ProjectDetails([Description("Project id")] Guid projectId) => Run(async () =>
    {
        var p = (await board.Projects()).FirstOrDefault(x => x.Id == projectId)
            ?? throw new BoardException($"No project with id {projectId}.");
        return new
        {
            p.Id, p.Name, p.AreaId, p.Client, p.Workflow, p.Stage, p.StageSince,
            stageInstructions = p.Workflow is { } w && p.Stage is { } s ? board.RequireWorkflow(w).Stage(s)?.Text : null,
            links = (await board.Links()).Where(l => l.ProjectId == p.Id).Select(View),
            openTasks = (await board.Tasks()).Where(t => t.ProjectId == p.Id).Select(t => new { t.Id, t.Title, t.State, t.Due, t.Tags }),
        };
    });

    [McpServerTool(Name = "set_project_workflow")]
    [Description("Put a project on a workflow, at its first stage unless you name one. Returns the stage's instructions: follow them. Pass an empty workflow to take the project off its workflow (ask first).")]
    public Task<string> SetProjectWorkflow([Description("Project id")] Guid projectId,
        [Description("Workflow name, such as consulting")] string workflow,
        [Description("Stage to start at; the first stage if omitted")] string? stage = null) => Run(async () =>
        Staged(await board.SetProjectWorkflow(Actor, projectId, workflow, stage)));

    [McpServerTool(Name = "set_project_stage")]
    [Description("Move a project to another stage of its workflow. Say why. Returns the new stage's instructions: add its checklist tasks the project lacks.")]
    public Task<string> SetProjectStage([Description("Project id")] Guid projectId, string stage,
        [Description("The evidence for the move, in one sentence: \"Client replied accepting the proposal\"")] string reason) => Run(async () =>
        Staged(await board.SetProjectStage(Actor with { Note = reason }, projectId, stage)));

    [McpServerTool(Name = "set_project_client")]
    [Description("Record who a project's work is for. An empty string clears it.")]
    public Task<string> SetProjectClient([Description("Project id")] Guid projectId, string client) => Run(async () =>
    {
        var p = await board.SetProjectClient(Actor, projectId, client);
        return new { p.Id, p.Client };
    });

    [McpServerTool(Name = "add_project_link")]
    [Description("Link a whole project to something that lives elsewhere: its Drive folder (kind drive-folder), a document (doc), the email thread that started it (email). Store a reference only.")]
    public Task<string> AddProjectLink(
        [Description("Project id")] Guid projectId,
        [Description("drive-folder, doc, email, github-repo, url, or another short kind")] string kind,
        [Description("Absolute URL that opens it")] string url,
        [Description("What it is called")] string label,
        [Description("The other system's own id, when it has one: a Drive file id, a Gmail thread id")] string? externalId = null)
        => Run(async () => View(await board.AddProjectLink(Actor, projectId, kind, url, label, externalId)));

    [McpServerTool(Name = "create_area")]
    [Description("Create a top-level area such as Home or Work. Areas belong to the person: only when they ask for one.")]
    public Task<string> CreateArea(string name) => Run(async () =>
    {
        var a = await board.CreateArea(Actor, name);
        return new { a.Id, a.Name };
    });

    [McpServerTool(Name = "add_link")]
    [Description("Link a task to something that lives elsewhere. Store a reference only, never the content.")]
    public Task<string> AddLink(
        [Description("Task id")] Guid taskId,
        [Description("What it is: email, github-issue, github-pr, calendar-event, doc, url, or another short kind")] string kind,
        [Description("Absolute URL that opens it")] string url,
        [Description("What it is called: an email subject, an issue title")] string label,
        [Description("The other system's own id, when it has one: a Gmail thread id, owner/repo#123")] string? externalId = null)
        => Run(async () => View(await board.AddLink(Actor, taskId, kind, url, label, externalId)));

    [McpServerTool(Name = "set_link_state")]
    [Description("Record what a linked thing looks like now, for example open, merged, closed or replied. Use after checking it at its source.")]
    public Task<string> SetLinkState([Description("Link id")] Guid linkId, string state) => Run(async () =>
    {
        await board.SetLinkState(Actor, linkId, state);
        return new { linkId, state };
    });

    [McpServerTool(Name = "delete_link", Destructive = true)]
    [Description("Remove a link from its task.")]
    public Task<string> DeleteLink([Description("Link id")] Guid linkId) => Run(async () =>
    {
        await board.DeleteLink(Actor, linkId);
        return new { deleted = linkId };
    });

    [McpServerTool(Name = "find_links", ReadOnly = true)]
    [Description("Which of these external ids are already linked, with their task's title and state. Use before importing, so nothing comes in twice.")]
    public Task<string> FindLinks([Description("External ids, such as gtask:abc123")] string[] externalIds) => Run(async () =>
    {
        var links = await board.LinksByExternalId(externalIds.Select(x => x.Trim()).Where(x => x.Length > 0).ToArray());
        var tasks = (await board.Tasks(includeClosed: true)).ToDictionary(t => t.Id);
        return links.Select(l => new
        {
            l.ExternalId, linkId = l.Id, l.TaskId, l.ProjectId,
            task = l.TaskId is { } id && tasks.TryGetValue(id, out var t) ? new { t.Title, t.State } : null,
        });
    });

    [McpServerTool(Name = "import_sources", ReadOnly = true)]
    [Description("Places outside this system that hold the person's tasks, and how to import from each. Read when asked to import, or during a sweep.")]
    public Task<string> ImportSources() => Run(() => Task.FromResult(sources.Describe()));

    [McpServerTool(Name = "list_inbox", ReadOnly = true)]
    [Description("Captured text waiting for triage, oldest first.")]
    public Task<string> ListInbox() => Run(async () =>
        (await board.Inbox()).Select(e => new { e.Id, e.Text, e.Source, e.CapturedAt }));

    [McpServerTool(Name = "capture")]
    [Description("Put raw text into the inbox without deciding anything about it. Use when the person dumps thoughts and wants them sorted later.")]
    public Task<string> Capture(string text) => Run(async () =>
    {
        var e = await board.Capture(Actor, text, "claude");
        return new { e.Id, e.CapturedAt };
    });

    [McpServerTool(Name = "mark_triaged")]
    [Description("Mark an inbox entry as dealt with, after turning it into tasks or changes to tasks.")]
    public Task<string> MarkTriaged([Description("Inbox entry id")] Guid entryId) => Run(async () =>
    {
        await board.MarkTriaged(Actor, entryId);
        return new { triaged = entryId };
    });

    // ---- helpers ---------------------------------------------------------------

    private static object View(TaskItem t, IEnumerable<Link> links) => new
    {
        t.Id, t.Title, t.Notes, t.State, t.Due, t.AreaId, t.ProjectId,
        tags = t.Tags.Count > 0 ? t.Tags : null,
        t.CreatedAt, t.CompletedAt,
        links = links.Select(View).ToArray() is { Length: > 0 } l ? l : null,
    };

    private object Staged(Project p) => new
    {
        p.Id, p.Name, p.Workflow, p.Stage, p.StageSince,
        stageInstructions = p.Workflow is { } w && p.Stage is { } s ? board.RequireWorkflow(w).Stage(s)?.Text : null,
    };

    private static object View(Link l) => new { l.Id, l.Kind, l.Label, l.Url, l.ExternalId, l.State, l.StateCheckedAt };

    private static DateOnly? ParseDate(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null
        : DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d
        : throw new BoardException("Dates must be yyyy-MM-dd.");

    /// <summary>A refusal comes back as words Claude can act on, not as a transport error.</summary>
    private static async Task<string> Run<T>(Func<Task<T>> action)
    {
        try { return JsonSerializer.Serialize(await action(), Json.Options); }
        catch (BoardException e) { return "Refused: " + e.Message; }
    }
}

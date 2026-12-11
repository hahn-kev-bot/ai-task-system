using AiTasks.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AiTasks.Tests;

public sealed class BoardTests : IAsyncLifetime
{
    private static readonly Actor Me = new(ActorKind.Person, "kevin");
    private static readonly Actor Sweep = new(ActorKind.Sweep, "kevin", "run-7");

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"aitasks-test-{Guid.NewGuid():N}.sqlite");
    private ServiceProvider _services = null!;
    private Board _board = null!;

    public async Task InitializeAsync()
    {
        _services = new ServiceCollection().AddAiTasks(_dbPath).BuildServiceProvider();
        await _services.OpenReplica();
        _board = _services.CreateScope().ServiceProvider.GetRequiredService<Board>();
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }

    [Fact]
    public async Task A_new_task_is_open_in_its_area_and_project()
    {
        var work = await _board.CreateArea(Me, "Work");
        var project = await _board.CreateProject(Me, work.Id, "Harmony");

        var task = await _board.AddTask(Me, "Review PR", work.Id, project.Id, tags: ["#Review", "review"]);

        Assert.Equal(TaskState.NeedsAction, task.State);
        Assert.Equal(project.Id, task.ProjectId);
        Assert.Equal(["review"], task.Tags);
        Assert.Single(await _board.Tasks());
    }

    [Fact]
    public async Task Completing_a_task_stamps_it_and_hides_it_from_the_open_list()
    {
        var home = await _board.CreateArea(Me, "Home");
        var task = await _board.AddTask(Me, "Fix the tap", home.Id);

        var done = await _board.UpdateTask(Sweep, task.Id, new TaskPatch { State = TaskState.Completed });

        Assert.NotNull(done.CompletedAt);
        Assert.Empty(await _board.Tasks());
        Assert.Single(await _board.Tasks(includeClosed: true));

        var reopened = await _board.UpdateTask(Me, task.Id, new TaskPatch { State = TaskState.NeedsAction });
        Assert.Null(reopened.CompletedAt);
    }

    [Fact]
    public async Task One_update_is_one_commit_carrying_the_actor()
    {
        var home = await _board.CreateArea(Me, "Home");
        var task = await _board.AddTask(Me, "Fix the tap", home.Id);
        var db = _services.CreateScope().ServiceProvider.GetRequiredService<TasksDbContext>();
        var before = await db.Commits.CountAsync();

        await _board.UpdateTask(Sweep, task.Id, new TaskPatch
        {
            Title = "Fix the kitchen tap", Due = new DateOnly(2026, 12, 1), AddTags = ["plumbing"],
        });

        var commits = await db.Commits.AsNoTracking().ToListAsync();
        Assert.Equal(before + 1, commits.Count);
        var last = commits.OrderBy(c => c.HybridDateTime.DateTime).ThenBy(c => c.HybridDateTime.Counter).Last();
        Assert.Equal("kevin", last.Metadata.AuthorId);
        Assert.Equal("sweep", last.Metadata["actor"]);
        Assert.Equal("run-7", last.Metadata["run"]);
    }

    [Fact]
    public async Task Deleting_a_project_leaves_its_tasks_loose_in_the_area()
    {
        var work = await _board.CreateArea(Me, "Work");
        var project = await _board.CreateProject(Me, work.Id, "Old plan");
        var task = await _board.AddTask(Me, "Still matters", work.Id, project.Id);

        await _board.DeleteProject(Me, project.Id);

        var after = await _board.RequireTask(task.Id);
        Assert.Null(after.ProjectId);
        Assert.Equal(work.Id, after.AreaId);
        Assert.Empty(await _board.Projects());
    }

    [Fact]
    public async Task Deleting_a_task_deletes_its_links()
    {
        var work = await _board.CreateArea(Me, "Work");
        var task = await _board.AddTask(Me, "Review PR", work.Id);
        var link = await _board.AddLink(Me, task.Id, "github-pr", "https://github.com/sillsdev/harmony/pull/1", "harmony#1", "sillsdev/harmony#1");
        await _board.SetLinkState(Sweep, link.Id, "Merged");
        Assert.Equal("merged", (await _board.Links()).Single().State);

        await _board.DeleteTask(Me, task.Id);

        Assert.Empty(await _board.Links());
        await Assert.ThrowsAsync<BoardException>(() => _board.RequireTask(task.Id));
    }

    [Fact]
    public async Task Moving_a_task_to_a_project_takes_that_projects_area()
    {
        var work = await _board.CreateArea(Me, "Work");
        var home = await _board.CreateArea(Me, "Home");
        var garden = await _board.CreateProject(Me, home.Id, "Garden");
        var task = await _board.AddTask(Me, "Buy seeds", work.Id);

        var moved = await _board.UpdateTask(Me, task.Id, new TaskPatch { ProjectId = garden.Id });
        Assert.Equal(home.Id, moved.AreaId);

        var back = await _board.UpdateTask(Me, task.Id, new TaskPatch { AreaId = work.Id });
        Assert.Equal(work.Id, back.AreaId);
        Assert.Null(back.ProjectId);
    }

    [Fact]
    public async Task Captured_text_waits_in_the_inbox_until_triaged()
    {
        var entry = await _board.Capture(Me, "  call the dentist, also renew passport ", "phone");
        Assert.Equal("call the dentist, also renew passport", entry.Text);
        Assert.Single(await _board.Inbox());

        await _board.MarkTriaged(new Actor(ActorKind.Triage, "kevin"), entry.Id);

        Assert.Empty(await _board.Inbox());
        Assert.Single(await _board.Inbox(includeTriaged: true));
    }

    [Fact]
    public async Task Empty_titles_and_duplicate_areas_are_refused()
    {
        var work = await _board.CreateArea(Me, "Work");
        await Assert.ThrowsAsync<BoardException>(() => _board.CreateArea(Me, "work"));
        await Assert.ThrowsAsync<BoardException>(() => _board.AddTask(Me, "   ", work.Id));
        await Assert.ThrowsAsync<BoardException>(() => _board.AddTask(new Actor(ActorKind.Claude, ""), "x", work.Id));
    }

    [Fact]
    public async Task Links_are_found_by_external_id_so_an_import_never_doubles()
    {
        var work = await _board.CreateArea(Me, "Work");
        var task = await _board.AddTask(Me, "Annual review: Tim", work.Id);
        await _board.AddLink(Me, task.Id, "email", "https://mail.google.com/mail/#all/1a1e", "Annual review: Tim", "gtask:abc");
        await _board.AddLink(Me, task.Id, "url", "https://example.org", "Other");

        var found = await _board.LinksByExternalId(["gtask:abc", "gtask:missing"]);

        Assert.Equal(task.Id, Assert.Single(found).TaskId);
        Assert.Empty(await _board.LinksByExternalId([]));
    }

    [Fact]
    public async Task Activity_reads_commits_back_newest_first_with_who_and_why()
    {
        var work = await _board.CreateArea(Me, "Work");
        var task = await _board.AddTask(Me, "Send the proposal", work.Id);
        await _board.UpdateTask(Sweep with { Note = "It was waiting on the draft." }, task.Id,
            new TaskPatch { Due = new DateOnly(2026, 12, 18), AddTags = ["writing"] });
        await _board.UpdateTask(Me, task.Id, new TaskPatch { State = TaskState.Completed });

        var feed = _services.CreateScope().ServiceProvider.GetRequiredService<ActivityFeed>();
        var items = await feed.Recent();

        Assert.Equal("Checked off “Send the proposal”", Assert.Single(items[0].Lines));
        Assert.Equal("person", items[0].Actor);
        Assert.Equal("sweep", items[1].Actor);
        Assert.Equal("It was waiting on the draft.", items[1].Note);
        Assert.Equal(["Set “Send the proposal” due Fri 18 Dec", "Tagged “Send the proposal” writing"], items[1].Lines);
        Assert.Equal("Created the area Work", Assert.Single(items[^1].Lines));
    }
}

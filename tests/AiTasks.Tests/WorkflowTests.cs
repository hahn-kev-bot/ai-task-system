using AiTasks.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using SIL.Harmony;

namespace AiTasks.Tests;

public sealed class WorkflowTests : IAsyncLifetime
{
    private static readonly Actor Claude = new(ActorKind.Claude, "kevin");

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"aitasks-workflow-{Guid.NewGuid():N}");
    private ServiceProvider _services = null!;
    private Board _board = null!;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_dir);
        _services = new ServiceCollection().AddAiTasks(Path.Combine(_dir, "tasks.sqlite")).BuildServiceProvider();
        await _services.OpenReplica();
        _board = _services.CreateScope().ServiceProvider.GetRequiredService<Board>();
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void The_consulting_workflow_ships_with_its_stages_in_order()
    {
        var consulting = new Workflows().Find("consulting");

        Assert.NotNull(consulting);
        Assert.Equal(["Lead", "Scoping", "Proposal", "Agreed", "Delivery", "Handover", "Closed", "Lost"],
            consulting.Stages.Select(s => s.Name));
        Assert.Equal(["Closed", "Lost"], consulting.Stages.Where(s => s.Final).Select(s => s.Name));
        Assert.Contains("Create the project's Drive folder", consulting.Stage("scoping")!.Text);
    }

    [Fact]
    public void A_file_in_the_override_folder_replaces_a_built_in_workflow()
    {
        var folder = Path.Combine(_dir, "workflows");
        Directory.CreateDirectory(folder);
        // Written as a Windows editor would, with CRLF.
        File.WriteAllText(Path.Combine(folder, "consulting.md"), "# Mine\r\n\r\n## Asked\r\n\r\n## Done\r\n\r\nFinal.\r\n");

        var consulting = new Workflows(folder).Find("Consulting")!;

        Assert.Equal(["Asked", "Done"], consulting.Stages.Select(s => s.Name));
        Assert.True(consulting.Stage("done")!.Final);
    }

    [Fact]
    public async Task A_project_starts_at_the_first_stage_and_moves_with_a_reason()
    {
        var work = await _board.CreateArea(Claude, "Work");
        var project = await _board.CreateProject(Claude, work.Id, "Dictionary app review");

        var started = await _board.SetProjectWorkflow(Claude, project.Id, "Consulting");
        Assert.Equal("consulting", started.Workflow);
        Assert.Equal("Lead", started.Stage);
        Assert.NotNull(started.StageSince);

        var moved = await _board.SetProjectStage(Claude with { Note = "Call booked for Tuesday" }, project.Id, "scoping");
        Assert.Equal("Scoping", moved.Stage);
        Assert.True(moved.StageSince > started.StageSince);

        var commit = (await _services.GetRequiredService<DataModel>().GetSyncState()).ClientHeads.Count;
        Assert.Equal(1, commit);

        await _board.SetProjectClient(Claude, project.Id, "  Payap University  ");
        Assert.Equal("Payap University", (await _board.Projects()).Single().Client);

        var off = await _board.SetProjectWorkflow(Claude, project.Id, null);
        Assert.Null(off.Workflow);
        Assert.Null(off.Stage);
    }

    [Fact]
    public async Task Unknown_workflows_and_stages_are_refused_with_the_known_ones()
    {
        var work = await _board.CreateArea(Claude, "Work");
        var project = await _board.CreateProject(Claude, work.Id, "Plain list");

        var noStage = await Assert.ThrowsAsync<BoardException>(() => _board.SetProjectStage(Claude, project.Id, "Lead"));
        Assert.Contains("no workflow", noStage.Message);

        var noFlow = await Assert.ThrowsAsync<BoardException>(() => _board.SetProjectWorkflow(Claude, project.Id, "gardening"));
        Assert.Contains("consulting", noFlow.Message);

        await _board.SetProjectWorkflow(Claude, project.Id, "consulting");
        var badStage = await Assert.ThrowsAsync<BoardException>(() => _board.SetProjectStage(Claude, project.Id, "Invoiced"));
        Assert.Contains("Handover", badStage.Message);
    }

    [Fact]
    public async Task A_project_link_belongs_to_the_project_and_goes_when_it_does()
    {
        var work = await _board.CreateArea(Claude, "Work");
        var project = await _board.CreateProject(Claude, work.Id, "Workshop platform");
        var task = await _board.AddTask(Claude, "Send proposal", work.Id, project.Id);
        await _board.AddLink(Claude, task.Id, "email", "https://mail.google.com/mail/u/0/#all/abc", "Re: workshop");

        var folder = await _board.AddProjectLink(Claude, project.Id, "Drive-Folder", "https://drive.google.com/drive/folders/xyz", "Workshop platform", "xyz");

        Assert.Equal(project.Id, folder.ProjectId);
        Assert.Null(folder.TaskId);
        Assert.Equal("drive-folder", folder.Kind);
        Assert.Equal(2, (await _board.Links()).Count);

        await _board.DeleteProject(Claude, project.Id);

        var left = Assert.Single(await _board.Links());
        Assert.Equal(task.Id, left.TaskId);
    }
}

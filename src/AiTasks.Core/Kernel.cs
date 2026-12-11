using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SIL.Harmony;
using SIL.Harmony.Changes;
using SIL.Harmony.Config;
using SIL.Harmony.Core;
using SIL.Harmony.Db;

namespace AiTasks.Core;

public class TasksDbContext(DbContextOptions<TasksDbContext> options, IOptions<HarmonyConfig> crdtConfig)
    : DbContext(options), ICrdtDbContext
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.UseCrdt(crdtConfig.Value);

    public DbSet<Commit> Commits => Set<Commit>();
    public DbSet<ChangeEntity<IChange>> ChangeEntities => Set<ChangeEntity<IChange>>();
    public DbSet<ObjectSnapshot> Snapshots => Set<ObjectSnapshot>();
}

public static class Kernel
{
    /// <summary>Registers one replica: one SQLite file holding one person's tasks.</summary>
    public static IServiceCollection AddAiTasks(this IServiceCollection services, string dbPath)
    {
        services.AddDbContext<TasksDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));
        services.AddCrdtData<TasksDbContext>(Configure);
        services.AddSingleton<ChangeSignal>();
        // The host may register one with an override folder first.
        services.TryAddSingleton(new Workflows());
        services.AddScoped<Board>();
        services.AddScoped<ActivityFeed>();
        return services;
    }

    /// <summary>
    /// Call once at startup, before anything resolves a <see cref="Board"/>:
    /// Harmony reads the database as soon as its services are built, so the tables must exist first.
    /// </summary>
    public static async Task OpenReplica(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TasksDbContext>().Database;
        await AdoptPreMigrationDatabase(db);
        await db.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<DataModel>().ReconcileModelVersions();
    }

    /// <summary>
    /// The first slice created its database with EnsureCreated, which leaves no migration history.
    /// Such a database already has the schema of the first migration, so record that one as applied.
    /// </summary>
    private static async Task AdoptPreMigrationDatabase(Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade db)
    {
        async Task<bool> HasTable(string name) => await db
            .SqlQuery<int>($"SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table' AND name = {name}")
            .SingleAsync() > 0;

        if (!await HasTable("Commits") || await HasTable("__EFMigrationsHistory")) return;
        var first = db.GetMigrations().First();
        await db.ExecuteSqlRawAsync(
            """
            CREATE TABLE "__EFMigrationsHistory" (
                "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
                "ProductVersion" TEXT NOT NULL);
            """);
        await db.ExecuteSqlAsync($"INSERT INTO \"__EFMigrationsHistory\" VALUES ({first}, '10.0.7')");
    }

    public static void Configure(HarmonyConfig config)
    {
        config.EnableProjectedTables = true;
        config.ChangeTypeListBuilder
            .Add<CreateAreaChange>()
            .Add<RenameAreaChange>()
            .Add<CreateProjectChange>()
            .Add<RenameProjectChange>()
            .Add<CreateTaskChange>()
            .Add<SetTaskTitleChange>()
            .Add<SetTaskNotesChange>()
            .Add<SetTaskStateChange>()
            .Add<SetTaskDueChange>()
            .Add<MoveTaskChange>()
            .Add<AddTaskTagChange>()
            .Add<RemoveTaskTagChange>()
            .Add<CreateLinkChange>()
            .Add<SetLinkStateChange>()
            .Add<CaptureChange>()
            .Add<MarkTriagedChange>()
            .Add<SetProjectWorkflowChange>()
            .Add<SetProjectStageChange>()
            .Add<SetProjectClientChange>()
            .Add<CreateProjectLinkChange>()
            .Add<DeleteChange<Area>>()
            .Add<DeleteChange<Project>>()
            .Add<DeleteChange<TaskItem>>()
            .Add<DeleteChange<Link>>()
            .Add<DeleteChange<InboxEntry>>();
        // Append-only: released versions are never edited, new change types go in a new version.
        config.ModelVersionBuilder
            .Add(0, "First slice", v => v
                .Change<CreateAreaChange>()
                .Change<RenameAreaChange>()
                .Change<CreateProjectChange>()
                .Change<RenameProjectChange>()
                .Change<CreateTaskChange>()
                .Change<SetTaskTitleChange>()
                .Change<SetTaskNotesChange>()
                .Change<SetTaskStateChange>()
                .Change<SetTaskDueChange>()
                .Change<MoveTaskChange>()
                .Change<AddTaskTagChange>()
                .Change<RemoveTaskTagChange>()
                .Change<CreateLinkChange>()
                .Change<SetLinkStateChange>()
                .Change<CaptureChange>()
                .Change<MarkTriagedChange>()
                .Change<DeleteChange<Area>>()
                .Change<DeleteChange<Project>>()
                .Change<DeleteChange<TaskItem>>()
                .Change<DeleteChange<Link>>()
                .Change<DeleteChange<InboxEntry>>())
            .Add(1, "Project workflows", v => v
                .Change<SetProjectWorkflowChange>()
                .Change<SetProjectStageChange>()
                .Change<SetProjectClientChange>()
                .Change<CreateProjectLinkChange>());
        config.ObjectTypeListBuilder.DefaultAdapter()
            .Add<Area>()
            .Add<Project>(b => b.HasIndex(p => p.AreaId))
            .Add<TaskItem>(b =>
            {
                b.HasIndex(t => t.AreaId);
                b.HasIndex(t => t.ProjectId);
            })
            .Add<Link>(b =>
            {
                b.HasIndex(l => l.TaskId);
                b.HasIndex(l => l.ProjectId);
            })
            .Add<InboxEntry>();
    }
}

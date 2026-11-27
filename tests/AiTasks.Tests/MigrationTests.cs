using AiTasks.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AiTasks.Tests;

public sealed class MigrationTests : IDisposable
{
    private readonly List<string> _paths = [];

    private string NewPath()
    {
        _paths.Add(Path.Combine(Path.GetTempPath(), $"aitasks-test-{Guid.NewGuid():N}.sqlite"));
        return _paths[^1];
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _paths.ForEach(File.Delete);
    }

    private static Dictionary<string, string> Schema(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name, sql FROM sqlite_master WHERE sql IS NOT NULL AND name NOT LIKE '%EFMigrations%'";
        using var reader = command.ExecuteReader();
        var schema = new Dictionary<string, string>();
        while (reader.Read()) schema[reader.GetString(0)] = reader.GetString(1);
        return schema;
    }

    [Fact]
    public async Task A_database_from_before_migrations_is_adopted_with_its_data()
    {
        // The first slice made its database this way.
        var oldPath = NewPath();
        await using (var old = new ServiceCollection().AddAiTasks(oldPath).BuildServiceProvider())
        {
            await using var scope = old.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<TasksDbContext>().Database.EnsureCreatedAsync();
            await scope.ServiceProvider.GetRequiredService<Board>().CreateArea(new Actor(ActorKind.Person, "kevin"), "Work");
        }

        await using var services = new ServiceCollection().AddAiTasks(oldPath).BuildServiceProvider();
        await services.OpenReplica();
        await services.OpenReplica(); // and again, as on every later start

        await using var after = services.CreateAsyncScope();
        Assert.Equal("Work", (await after.ServiceProvider.GetRequiredService<Board>().Areas()).Single().Name);
        var db = after.ServiceProvider.GetRequiredService<TasksDbContext>().Database;
        Assert.Empty(await db.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task The_first_migration_builds_the_schema_the_first_slice_had()
    {
        var created = NewPath();
        await using (var a = new ServiceCollection().AddAiTasks(created).BuildServiceProvider())
        {
            await using var scope = a.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<TasksDbContext>().Database.EnsureCreatedAsync();
        }
        var migrated = NewPath();
        await using (var b = new ServiceCollection().AddAiTasks(migrated).BuildServiceProvider())
        {
            await using var scope = b.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<TasksDbContext>().Database.MigrateAsync("Initial");
        }

        Assert.Equal(Schema(created).OrderBy(kv => kv.Key), Schema(migrated).OrderBy(kv => kv.Key));
    }
}

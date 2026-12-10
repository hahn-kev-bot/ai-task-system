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

    /// <summary>Every table's columns (in name order, since added columns go last) and every index.</summary>
    private static SortedDictionary<string, string> Schema(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.name, m.type, m.sql, group_concat(c.name || ' ' || c."type" || ' ' || c."notnull" || ' ' || c.pk, ', ')
            FROM sqlite_master m LEFT JOIN pragma_table_info(m.name) c
            WHERE m.sql IS NOT NULL AND m.name NOT LIKE '%EFMigrations%'
            GROUP BY m.name ORDER BY m.name
            """;
        using var reader = command.ExecuteReader();
        var schema = new SortedDictionary<string, string>();
        while (reader.Read())
            schema[reader.GetString(0)] = reader.GetString(1) == "table"
                ? string.Join(", ", reader.GetString(3).Split(", ").Order())
                : reader.GetString(2);
        return schema;
    }

    [Fact]
    public async Task A_database_from_before_migrations_is_adopted_with_its_data()
    {
        // The first slice made its database with EnsureCreated, which built the Initial migration's schema
        // (checked when migrations were introduced) and kept no history. Rebuild one like it.
        var oldPath = NewPath();
        await using (var old = new ServiceCollection().AddAiTasks(oldPath).BuildServiceProvider())
        {
            await using var scope = old.CreateAsyncScope();
            var oldDb = scope.ServiceProvider.GetRequiredService<TasksDbContext>().Database;
            await oldDb.MigrateAsync("Initial");
            await oldDb.ExecuteSqlRawAsync("DROP TABLE \"__EFMigrationsHistory\"; DROP TABLE IF EXISTS \"__EFMigrationsLock\";");
            await using var raw = new SqliteConnection($"Data Source={oldPath}");
            await raw.OpenAsync();
            await using var insert = raw.CreateCommand();
            insert.CommandText = """
                INSERT INTO "Commits" VALUES ('11111111-1111-1111-1111-111111111111', 'h', 'p', 0, 0, '2026-11-20 00:00:00+00:00', '{}', '22222222-2222-2222-2222-222222222222');
                INSERT INTO "Area" ("Id", "Name", "Order") VALUES ('33333333-3333-3333-3333-333333333333', 'Work', 1);
                """;
            await insert.ExecuteNonQueryAsync();
        }

        await using var services = new ServiceCollection().AddAiTasks(oldPath).BuildServiceProvider();
        await services.OpenReplica();
        await services.OpenReplica(); // and again, as on every later start

        await using var after = services.CreateAsyncScope();
        var db = after.ServiceProvider.GetRequiredService<TasksDbContext>().Database;
        Assert.Empty(await db.GetPendingMigrationsAsync());
        await using var cx = new SqliteConnection($"Data Source={oldPath}");
        await cx.OpenAsync();
        await using var read = cx.CreateCommand();
        read.CommandText = "SELECT \"Name\" FROM \"Area\"";
        Assert.Equal("Work", await read.ExecuteScalarAsync());
    }

    [Fact]
    public async Task The_migrations_together_build_the_schema_of_the_current_model()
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
            await scope.ServiceProvider.GetRequiredService<TasksDbContext>().Database.MigrateAsync();
        }

        Assert.Equal(Schema(created), Schema(migrated));
    }
}

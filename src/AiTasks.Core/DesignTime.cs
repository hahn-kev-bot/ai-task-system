using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace AiTasks.Core;

/// <summary>Lets `dotnet ef migrations add` build the context without a running host.</summary>
public class DesignTimeFactory : IDesignTimeDbContextFactory<TasksDbContext>
{
    public TasksDbContext CreateDbContext(string[] args) =>
        new ServiceCollection().AddAiTasks(Path.Combine(Path.GetTempPath(), "aitasks-design.sqlite"))
            .BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<TasksDbContext>();
}

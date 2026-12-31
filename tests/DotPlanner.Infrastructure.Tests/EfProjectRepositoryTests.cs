using DotPlanner.Domain.Entities;
using DotPlanner.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DotPlanner.Infrastructure.Tests;

public sealed class EfProjectRepositoryTests
{
    [Fact]
    public async Task SaveAsyncInsertsTaskForExistingProject()
    {
        var options = new DbContextOptionsBuilder<TestDatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new TestDatabaseContext(options);
        var projectId = Guid.NewGuid();
        context.Projects.Add(new ProjectRecord
        {
            Id = projectId,
            WorkspaceId = Guid.NewGuid(),
            Name = "Project"
        });
        await context.SaveChangesAsync();

        var repository = new EfProjectRepository(context);
        var project = await repository.GetByIdAsync(projectId);
        var task = project!.Board.CreateTask(Guid.NewGuid(), "Task");

        await repository.SaveAsync(project);

        var savedProject = await repository.GetByIdAsync(projectId);
        var savedTask = Assert.Single(savedProject!.Board.Tasks);
        Assert.Equal(task.Id, savedTask.Id);
        Assert.Equal(task.Title, savedTask.Title);
    }

    private sealed class TestDatabaseContext(DbContextOptions<TestDatabaseContext> options)
        : DotPlannerDbContext(options);
}
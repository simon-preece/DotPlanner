using DotPlanner.Application.Abstractions;
using DotPlanner.Domain.Entities;
using DotPlanner.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace DotPlanner.Infrastructure.Persistence;

public sealed class EfProjectRepository(DotPlannerDbContext context) : IProjectRepository
{
    public async Task<Project?> GetByIdAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var record = await context.Projects
            .Include(project => project.Restrictions)
            .Include(project => project.Tasks)
            .SingleOrDefaultAsync(project => project.Id == projectId, cancellationToken);
        return record is null ? null : ToDomain(record);
    }

    public async Task<IReadOnlyList<Project>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default)
    {
        var records = await context.Projects
            .Include(project => project.Restrictions)
            .Include(project => project.Tasks)
            .Where(project => project.WorkspaceId == workspaceId)
            .ToArrayAsync(cancellationToken);
        return records.Select(ToDomain).ToArray();
    }

    public async Task SaveAsync(Project project, CancellationToken cancellationToken = default)
    {
        var record = await context.Projects
            .Include(existing => existing.Restrictions)
            .Include(existing => existing.Tasks)
            .SingleOrDefaultAsync(existing => existing.Id == project.Id, cancellationToken);
        if (record is null)
        {
            record = new ProjectRecord
            {
                Id = project.Id,
                WorkspaceId = project.WorkspaceId,
                Name = project.Name
            };
            context.Projects.Add(record);
        }

        record.HasRestrictedAccess = project.HasRestrictedAccess;
        var restrictionAccountIds = project.RestrictedAccountIds.ToHashSet();
        foreach (var restriction in record.Restrictions.ToArray())
        {
            if (!restrictionAccountIds.Remove(restriction.AccountId))
            {
                record.Restrictions.Remove(restriction);
            }
        }

        record.Restrictions.AddRange(restrictionAccountIds.Select(accountId => new ProjectRestrictionRecord
        {
            ProjectId = project.Id,
            AccountId = accountId
        }));

        var tasksById = project.Board.Tasks.ToDictionary(task => task.Id);
        foreach (var existingTask in record.Tasks.ToArray())
        {
            if (tasksById.Remove(existingTask.Id, out var task))
            {
                existingTask.Title = task.Title;
                existingTask.Description = task.Description;
                existingTask.AssigneeAccountId = task.AssigneeAccountId;
                existingTask.Column = (int)task.Column;
                existingTask.CreatedAt = task.CreatedAt;
            }
            else
            {
                record.Tasks.Remove(existingTask);
            }
        }

        var newTasks = tasksById.Values.Select(task => new TaskRecord
        {
            Id = task.Id,
            ProjectId = project.Id,
            Title = task.Title,
            Description = task.Description,
            AssigneeAccountId = task.AssigneeAccountId,
            Column = (int)task.Column,
            CreatedAt = task.CreatedAt
        });
        context.Set<TaskRecord>().AddRange(newTasks);

        await context.SaveChangesAsync(cancellationToken);
    }

    private static Project ToDomain(ProjectRecord record)
    {
        var project = new Project(record.Id, record.WorkspaceId, record.Name);
        if (record.HasRestrictedAccess)
        {
            project.RestrictAccessTo(record.Restrictions.Select(restriction => restriction.AccountId));
        }

        foreach (var task in record.Tasks)
        {
            var column = Enum.IsDefined(typeof(WorkflowColumn), task.Column)
                ? (WorkflowColumn)task.Column
                : WorkflowColumn.Backlog;
            project.Board.RehydrateTask(
                task.Id,
                task.Title,
                task.Description,
                task.AssigneeAccountId,
                column,
                task.CreatedAt);
        }

        return project;
    }
}
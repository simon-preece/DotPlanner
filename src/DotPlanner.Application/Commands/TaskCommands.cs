using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Domain.Entities;
using DotPlanner.Domain.Enums;

namespace DotPlanner.Application.Commands;

public sealed record CreateTaskCommand(
    Guid AccountId,
    Guid ProjectId,
    string Title,
    string? Description = null,
    Guid? AssigneeAccountId = null) : IRequest<TaskItem>;

public sealed record MoveTaskCommand(Guid AccountId, Guid ProjectId, Guid TaskId, WorkflowColumn Column) : IRequest<Unit>;

public sealed record AssignTaskCommand(Guid AccountId, Guid ProjectId, Guid TaskId, Guid? AssigneeAccountId) : IRequest<Unit>;

public sealed class CreateTaskHandler(ProjectAccessResolver access, IProjectRepository projects) : IRequestHandler<CreateTaskCommand, TaskItem>
{
    public async Task<TaskItem> HandleAsync(CreateTaskCommand command, CancellationToken cancellationToken = default)
    {
        var project = await access.RequireAccessibleProjectAsync(command.AccountId, command.ProjectId, cancellationToken);
        var task = project.Board.CreateTask(Guid.NewGuid(), command.Title, command.Description, command.AssigneeAccountId);
        await projects.SaveAsync(project, cancellationToken);
        return task;
    }
}

public sealed class MoveTaskHandler(ProjectAccessResolver access, IProjectRepository projects) : IRequestHandler<MoveTaskCommand, Unit>
{
    public async Task<Unit> HandleAsync(MoveTaskCommand command, CancellationToken cancellationToken = default)
    {
        var project = await access.RequireAccessibleProjectAsync(command.AccountId, command.ProjectId, cancellationToken);
        project.Board.MoveTask(command.TaskId, command.Column);
        await projects.SaveAsync(project, cancellationToken);
        return Unit.Value;
    }
}

public sealed class AssignTaskHandler(ProjectAccessResolver access, IProjectRepository projects) : IRequestHandler<AssignTaskCommand, Unit>
{
    public async Task<Unit> HandleAsync(AssignTaskCommand command, CancellationToken cancellationToken = default)
    {
        var project = await access.RequireAccessibleProjectAsync(command.AccountId, command.ProjectId, cancellationToken);
        project.Board.AssignTask(command.TaskId, command.AssigneeAccountId);
        await projects.SaveAsync(project, cancellationToken);
        return Unit.Value;
    }
}
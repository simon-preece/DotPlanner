using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Queries;
using DotPlanner.Domain.Entities;

namespace DotPlanner.Application.Tests;

public sealed class GetMyTasksHandlerTests
{
    [Fact]
    public async Task ReturnsAssignedTasksOnlyFromProjectsVisibleToMember()
    {
        var accountId = Guid.NewGuid();
        var hiddenAccountId = Guid.NewGuid();
        var team = new Team(Guid.NewGuid(), "Team");
        team.AddMember(accountId);
        var workspace = new Workspace(Guid.NewGuid(), team.Id, "Workspace");
        workspace.AddMember(accountId);
        var inheritedProject = new Project(Guid.NewGuid(), workspace.Id, "Inherited");
        var restrictedProject = new Project(Guid.NewGuid(), workspace.Id, "Restricted");
        restrictedProject.RestrictAccessTo([hiddenAccountId]);
        var visibleTaskId = Guid.NewGuid();
        var hiddenTaskId = Guid.NewGuid();
        inheritedProject.Board.CreateTask(visibleTaskId, "Visible", assigneeAccountId: accountId);
        restrictedProject.Board.CreateTask(hiddenTaskId, "Hidden", assigneeAccountId: accountId);

        var teamRepository = new FakeTeamRepository([team]);
        var workspaceRepository = new FakeWorkspaceRepository([workspace]);
        var projectRepository = new FakeProjectRepository([inheritedProject, restrictedProject]);
        var handler = new GetMyTasksHandler(teamRepository, workspaceRepository, projectRepository);

        var tasks = await handler.HandleAsync(accountId);

        var task = Assert.Single(tasks);
        Assert.Equal(visibleTaskId, task.TaskId);
        Assert.Equal(inheritedProject.Id, task.ProjectId);
    }

    private sealed class FakeTeamRepository(IReadOnlyList<Team> items) : ITeamRepository
    {
        public Task<Team?> GetByIdAsync(Guid teamId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.SingleOrDefault(team => team.Id == teamId));

        public Task<IReadOnlyList<Team>> ListForMemberAsync(Guid accountId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Team>>(items.Where(team => team.IsMember(accountId)).ToArray());

        public Task SaveAsync(Team team, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeWorkspaceRepository(IReadOnlyList<Workspace> items) : IWorkspaceRepository
    {
        public Task<Workspace?> GetByIdAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.SingleOrDefault(workspace => workspace.Id == workspaceId));

        public Task<IReadOnlyList<Workspace>> ListByTeamAsync(Guid teamId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Workspace>>(items.Where(workspace => workspace.TeamId == teamId).ToArray());

        public Task SaveAsync(Workspace workspace, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeProjectRepository(IReadOnlyList<Project> items) : IProjectRepository
    {
        public Task<Project?> GetByIdAsync(Guid projectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.SingleOrDefault(project => project.Id == projectId));

        public Task<IReadOnlyList<Project>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Project>>(items.Where(project => project.WorkspaceId == workspaceId).ToArray());

        public Task SaveAsync(Project project, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
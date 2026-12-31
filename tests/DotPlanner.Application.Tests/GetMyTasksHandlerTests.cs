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
        var organisation = new Organisation(Guid.NewGuid(), "Organisation");
        organisation.AddMember(accountId);
        var workspace = new Workspace(Guid.NewGuid(), organisation.Id, "Workspace");
        workspace.AddMember(accountId);
        var inheritedProject = new Project(Guid.NewGuid(), workspace.Id, "Inherited");
        var restrictedProject = new Project(Guid.NewGuid(), workspace.Id, "Restricted");
        restrictedProject.RestrictAccessTo([hiddenAccountId]);
        var visibleTaskId = Guid.NewGuid();
        var hiddenTaskId = Guid.NewGuid();
        inheritedProject.Board.CreateTask(visibleTaskId, "Visible", assigneeAccountId: accountId);
        restrictedProject.Board.CreateTask(hiddenTaskId, "Hidden", assigneeAccountId: accountId);

        var organisationRepository = new FakeOrganisationRepository([organisation]);
        var workspaceRepository = new FakeWorkspaceRepository([workspace]);
        var projectRepository = new FakeProjectRepository([inheritedProject, restrictedProject]);
        var handler = new GetMyTasksHandler(organisationRepository, workspaceRepository, projectRepository);

        var tasks = await handler.HandleAsync(new GetMyTasksQuery(accountId));

        var task = Assert.Single(tasks);
        Assert.Equal(visibleTaskId, task.TaskId);
        Assert.Equal(inheritedProject.Id, task.ProjectId);
    }

    private sealed class FakeOrganisationRepository(IReadOnlyList<Organisation> items) : IOrganisationRepository
    {
        public Task<Organisation?> GetByIdAsync(Guid organisationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.SingleOrDefault(organisation => organisation.Id == organisationId));

        public Task<IReadOnlyList<Organisation>> ListForMemberAsync(Guid accountId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Organisation>>(items.Where(organisation => organisation.IsMember(accountId)).ToArray());

        public Task SaveAsync(Organisation organisation, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeWorkspaceRepository(IReadOnlyList<Workspace> items) : IWorkspaceRepository
    {
        public Task<Workspace?> GetByIdAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.SingleOrDefault(workspace => workspace.Id == workspaceId));

        public Task<IReadOnlyList<Workspace>> ListByOrganisationAsync(Guid organisationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Workspace>>(items.Where(workspace => workspace.OrganisationId == organisationId).ToArray());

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
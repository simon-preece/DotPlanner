using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Commands;
using DotPlanner.Domain.Entities;
using DotPlanner.Domain.Enums;

namespace DotPlanner.Application.Tests;

public sealed class AccessManagementCommandTests
{
    [Fact]
    public async Task OrganisationAdministratorCanRestrictProjectToWorkspaceMember()
    {
        var administratorId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var (organisation, workspace, project) = CreateProject(administratorId, memberId);
        var organisations = new FakeOrganisationRepository([organisation]);
        var workspaces = new FakeWorkspaceRepository([workspace]);
        var projects = new FakeProjectRepository([project]);
        var accounts = new FakeAccountDirectory(new HashSet<Guid> { administratorId, memberId });
        var handler = new SetProjectAccessHandler(organisations, workspaces, projects, accounts);

        await handler.HandleAsync(new SetProjectAccessCommand(administratorId, project.Id, true, [memberId]));

        Assert.False(project.CanBeViewedBy(administratorId, isWorkspaceMember: true));
        Assert.True(project.CanBeViewedBy(memberId, isWorkspaceMember: true));
        Assert.True(projects.Saved);
    }

    [Fact]
    public async Task ProjectRestrictionCannotGrantAccessOutsideWorkspace()
    {
        var administratorId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var outsideWorkspaceId = Guid.NewGuid();
        var organisation = new Organisation(Guid.NewGuid(), "Organisation");
        organisation.AddMember(administratorId, OrganisationRole.Administrator);
        organisation.AddMember(memberId);
        var workspace = new Workspace(Guid.NewGuid(), organisation.Id, "Workspace");
        workspace.AddMember(administratorId);
        var project = new Project(Guid.NewGuid(), workspace.Id, "Project");
        var projects = new FakeProjectRepository([project]);
        var handler = new SetProjectAccessHandler(
            new FakeOrganisationRepository([organisation]),
            new FakeWorkspaceRepository([workspace]),
            projects,
            new FakeAccountDirectory(new HashSet<Guid> { administratorId, memberId, outsideWorkspaceId }));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.HandleAsync(new SetProjectAccessCommand(administratorId, project.Id, true, [memberId])));

        Assert.False(project.HasRestrictedAccess);
        Assert.False(projects.Saved);
    }

    private static (Organisation Organisation, Workspace Workspace, Project Project) CreateProject(Guid administratorId, Guid memberId)
    {
        var organisation = new Organisation(Guid.NewGuid(), "Organisation");
        organisation.AddMember(administratorId, OrganisationRole.Administrator);
        organisation.AddMember(memberId);
        var workspace = new Workspace(Guid.NewGuid(), organisation.Id, "Workspace");
        workspace.AddMember(administratorId);
        workspace.AddMember(memberId);
        return (organisation, workspace, new Project(Guid.NewGuid(), workspace.Id, "Project"));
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
        public bool Saved { get; private set; }

        public Task<Project?> GetByIdAsync(Guid projectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.SingleOrDefault(project => project.Id == projectId));

        public Task<IReadOnlyList<Project>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Project>>(items.Where(project => project.WorkspaceId == workspaceId).ToArray());

        public Task SaveAsync(Project project, CancellationToken cancellationToken = default)
        {
            Saved = true;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeAccountDirectory(IReadOnlySet<Guid> accountIds) : IAccountDirectory
    {
        public Task<bool> ExistsAsync(Guid accountId, CancellationToken cancellationToken = default) =>
            Task.FromResult(accountIds.Contains(accountId));
    }
}
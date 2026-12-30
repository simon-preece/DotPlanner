using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Commands;
using DotPlanner.Domain.Entities;
using DotPlanner.Domain.Enums;

namespace DotPlanner.Application.Tests;

public sealed class AccessManagementCommandTests
{
    [Fact]
    public async Task TeamAdministratorCanRestrictProjectToWorkspaceMember()
    {
        var administratorId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var (team, workspace, project) = CreateProject(administratorId, memberId);
        var teams = new FakeTeamRepository([team]);
        var workspaces = new FakeWorkspaceRepository([workspace]);
        var projects = new FakeProjectRepository([project]);
        var accounts = new FakeAccountDirectory(new HashSet<Guid> { administratorId, memberId });
        var handler = new SetProjectAccessHandler(teams, workspaces, projects, accounts);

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
        var team = new Team(Guid.NewGuid(), "Team");
        team.AddMember(administratorId, TeamRole.Administrator);
        team.AddMember(memberId);
        var workspace = new Workspace(Guid.NewGuid(), team.Id, "Workspace");
        workspace.AddMember(administratorId);
        var project = new Project(Guid.NewGuid(), workspace.Id, "Project");
        var projects = new FakeProjectRepository([project]);
        var handler = new SetProjectAccessHandler(
            new FakeTeamRepository([team]),
            new FakeWorkspaceRepository([workspace]),
            projects,
            new FakeAccountDirectory(new HashSet<Guid> { administratorId, memberId, outsideWorkspaceId }));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.HandleAsync(new SetProjectAccessCommand(administratorId, project.Id, true, [memberId])));

        Assert.False(project.HasRestrictedAccess);
        Assert.False(projects.Saved);
    }

    private static (Team Team, Workspace Workspace, Project Project) CreateProject(Guid administratorId, Guid memberId)
    {
        var team = new Team(Guid.NewGuid(), "Team");
        team.AddMember(administratorId, TeamRole.Administrator);
        team.AddMember(memberId);
        var workspace = new Workspace(Guid.NewGuid(), team.Id, "Workspace");
        workspace.AddMember(administratorId);
        workspace.AddMember(memberId);
        return (team, workspace, new Project(Guid.NewGuid(), workspace.Id, "Project"));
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
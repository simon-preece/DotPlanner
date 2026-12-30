using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Domain.Entities;

namespace DotPlanner.Application.Queries;

public sealed record TeamOverview(Team Team, IReadOnlyList<Workspace> Workspaces);

public sealed record WorkspaceOverview(Workspace Workspace, IReadOnlyList<Project> Projects);

public sealed class GetMyTeamsHandler(ITeamRepository teams)
{
    public Task<IReadOnlyList<Team>> HandleAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        teams.ListForMemberAsync(accountId, cancellationToken);
}

public sealed class GetTeamOverviewHandler(ITeamRepository teams, IWorkspaceRepository workspaces)
{
    public async Task<TeamOverview> HandleAsync(
        Guid accountId,
        Guid teamId,
        CancellationToken cancellationToken = default)
    {
        var team = await teams.GetByIdAsync(teamId, cancellationToken);
        if (team is null || !team.IsMember(accountId))
        {
            throw new ProjectAccessDeniedException();
        }

        var visibleWorkspaces = (await workspaces.ListByTeamAsync(teamId, cancellationToken))
            .Where(workspace => workspace.IsMember(accountId))
            .ToArray();
        return new TeamOverview(team, visibleWorkspaces);
    }
}

public sealed class GetWorkspaceOverviewHandler(
    ITeamRepository teams,
    IWorkspaceRepository workspaces,
    IProjectRepository projects)
{
    public async Task<WorkspaceOverview> HandleAsync(
        Guid accountId,
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        var workspace = await workspaces.GetByIdAsync(workspaceId, cancellationToken);
        if (workspace is null)
        {
            throw new ProjectAccessDeniedException();
        }

        var team = await teams.GetByIdAsync(workspace.TeamId, cancellationToken);
        if (team is null || !team.IsMember(accountId) || !workspace.IsMember(accountId))
        {
            throw new ProjectAccessDeniedException();
        }

        var visibleProjects = (await projects.ListByWorkspaceAsync(workspaceId, cancellationToken))
            .Where(project => project.CanBeViewedBy(accountId, isWorkspaceMember: true))
            .ToArray();
        return new WorkspaceOverview(workspace, visibleProjects);
    }
}
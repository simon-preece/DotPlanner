using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Domain.Entities;
using DotPlanner.Domain.Enums;

namespace DotPlanner.Application.Commands;

public sealed record CreateTeamCommand(Guid AccountId, string Name);

public sealed record CreateWorkspaceCommand(Guid AccountId, Guid TeamId, string Name);

public sealed record CreateProjectCommand(Guid AccountId, Guid WorkspaceId, string Name);

public sealed class CreateTeamHandler(ITeamRepository teams)
{
    public async Task<Team> HandleAsync(CreateTeamCommand command, CancellationToken cancellationToken = default)
    {
        var team = new Team(Guid.NewGuid(), command.Name);
        team.AddMember(command.AccountId, TeamRole.Administrator);
        await teams.SaveAsync(team, cancellationToken);
        return team;
    }
}

public sealed class CreateWorkspaceHandler(ITeamRepository teams, IWorkspaceRepository workspaces)
{
    public async Task<Workspace> HandleAsync(
        CreateWorkspaceCommand command,
        CancellationToken cancellationToken = default)
    {
        var team = await teams.GetByIdAsync(command.TeamId, cancellationToken);
        if (team is null || !team.IsAdministrator(command.AccountId))
        {
            throw new TeamAccessDeniedException();
        }

        var workspace = new Workspace(Guid.NewGuid(), team.Id, command.Name);
        workspace.AddMember(command.AccountId);
        await workspaces.SaveAsync(workspace, cancellationToken);
        return workspace;
    }
}

public sealed class CreateProjectHandler(
    ITeamRepository teams,
    IWorkspaceRepository workspaces,
    IProjectRepository projects)
{
    public async Task<Project> HandleAsync(
        CreateProjectCommand command,
        CancellationToken cancellationToken = default)
    {
        var workspace = await workspaces.GetByIdAsync(command.WorkspaceId, cancellationToken);
        var team = workspace is null ? null : await teams.GetByIdAsync(workspace.TeamId, cancellationToken);
        if (workspace is null || team is null || !team.IsMember(command.AccountId) || !workspace.IsMember(command.AccountId))
        {
            throw new ProjectAccessDeniedException();
        }

        var project = new Project(Guid.NewGuid(), workspace.Id, command.Name);
        await projects.SaveAsync(project, cancellationToken);
        return project;
    }
}
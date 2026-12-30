using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Domain.Entities;

namespace DotPlanner.Application.Commands;

public sealed record AddTeamMemberCommand(Guid AccountId, Guid TeamId, Guid MemberAccountId);

public sealed record AddWorkspaceMemberCommand(Guid AccountId, Guid WorkspaceId, Guid MemberAccountId);

public sealed record RemoveWorkspaceMemberCommand(Guid AccountId, Guid WorkspaceId, Guid MemberAccountId);

public sealed record SetProjectAccessCommand(
    Guid AccountId,
    Guid ProjectId,
    bool Restricted,
    IReadOnlyList<Guid> AllowedAccountIds);

public sealed class AddTeamMemberHandler(ITeamRepository teams, IAccountDirectory accounts)
{
    public async Task HandleAsync(AddTeamMemberCommand command, CancellationToken cancellationToken = default)
    {
        var team = await teams.GetByIdAsync(command.TeamId, cancellationToken);
        if (team is null || !team.IsAdministrator(command.AccountId))
        {
            throw new TeamAccessDeniedException();
        }

        if (!await accounts.ExistsAsync(command.MemberAccountId, cancellationToken))
        {
            throw new AccountNotFoundException();
        }

        team.AddMember(command.MemberAccountId);
        await teams.SaveAsync(team, cancellationToken);
    }
}

public sealed class AddWorkspaceMemberHandler(
    ITeamRepository teams,
    IWorkspaceRepository workspaces,
    IAccountDirectory accounts)
{
    public async Task HandleAsync(AddWorkspaceMemberCommand command, CancellationToken cancellationToken = default)
    {
        var workspace = await workspaces.GetByIdAsync(command.WorkspaceId, cancellationToken);
        var team = workspace is null ? null : await teams.GetByIdAsync(workspace.TeamId, cancellationToken);
        if (workspace is null || team is null || !team.IsAdministrator(command.AccountId))
        {
            throw new TeamAccessDeniedException();
        }

        if (!await accounts.ExistsAsync(command.MemberAccountId, cancellationToken))
        {
            throw new AccountNotFoundException();
        }

        if (!team.IsMember(command.MemberAccountId))
        {
            throw new ArgumentException("Workspace members must also be members of the containing Team.");
        }

        workspace.AddMember(command.MemberAccountId);
        await workspaces.SaveAsync(workspace, cancellationToken);
    }
}

public sealed class RemoveWorkspaceMemberHandler(ITeamRepository teams, IWorkspaceRepository workspaces)
{
    public async Task<bool> HandleAsync(
        RemoveWorkspaceMemberCommand command,
        CancellationToken cancellationToken = default)
    {
        var workspace = await workspaces.GetByIdAsync(command.WorkspaceId, cancellationToken);
        var team = workspace is null ? null : await teams.GetByIdAsync(workspace.TeamId, cancellationToken);
        if (workspace is null || team is null || !team.IsAdministrator(command.AccountId))
        {
            throw new TeamAccessDeniedException();
        }

        if (!workspace.RemoveMember(command.MemberAccountId))
        {
            return false;
        }

        await workspaces.SaveAsync(workspace, cancellationToken);
        return true;
    }
}

public sealed class SetProjectAccessHandler(
    ITeamRepository teams,
    IWorkspaceRepository workspaces,
    IProjectRepository projects,
    IAccountDirectory accounts)
{
    public async Task HandleAsync(SetProjectAccessCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command.AllowedAccountIds);
        var project = await projects.GetByIdAsync(command.ProjectId, cancellationToken);
        var workspace = project is null ? null : await workspaces.GetByIdAsync(project.WorkspaceId, cancellationToken);
        var team = workspace is null ? null : await teams.GetByIdAsync(workspace.TeamId, cancellationToken);
        if (project is null || workspace is null || team is null || !team.IsAdministrator(command.AccountId))
        {
            throw new TeamAccessDeniedException();
        }

        if (!command.Restricted)
        {
            project.ClearAccessRestriction();
        }
        else
        {
            foreach (var accountId in command.AllowedAccountIds)
            {
                if (!await accounts.ExistsAsync(accountId, cancellationToken))
                {
                    throw new AccountNotFoundException();
                }

                if (!team.IsMember(accountId) || !workspace.IsMember(accountId))
                {
                    throw new ArgumentException("Restricted Project access can only be granted to a member of its Workspace and Team.");
                }
            }

            project.RestrictAccessTo(command.AllowedAccountIds);
        }

        await projects.SaveAsync(project, cancellationToken);
    }
}
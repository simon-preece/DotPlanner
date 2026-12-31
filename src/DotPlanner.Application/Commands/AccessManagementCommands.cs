using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Domain.Entities;

namespace DotPlanner.Application.Commands;

public sealed record AddOrganisationMemberCommand(Guid AccountId, Guid OrganisationId, Guid MemberAccountId) : IRequest<Unit>;

public sealed record AddWorkspaceMemberCommand(Guid AccountId, Guid WorkspaceId, Guid MemberAccountId) : IRequest<Unit>;

public sealed record RemoveWorkspaceMemberCommand(Guid AccountId, Guid WorkspaceId, Guid MemberAccountId) : IRequest<bool>;

public sealed record SetProjectAccessCommand(
    Guid AccountId,
    Guid ProjectId,
    bool Restricted,
    IReadOnlyList<Guid> AllowedAccountIds) : IRequest<Unit>;

public sealed class AddOrganisationMemberHandler(IOrganisationRepository organisations, IAccountDirectory accounts) : IRequestHandler<AddOrganisationMemberCommand, Unit>
{
    public async Task<Unit> HandleAsync(AddOrganisationMemberCommand command, CancellationToken cancellationToken = default)
    {
        var organisation = await organisations.GetByIdAsync(command.OrganisationId, cancellationToken);
        if (organisation is null || !organisation.IsAdministrator(command.AccountId))
        {
            throw new OrganisationAccessDeniedException();
        }

        if (!await accounts.ExistsAsync(command.MemberAccountId, cancellationToken))
        {
            throw new AccountNotFoundException();
        }

        organisation.AddMember(command.MemberAccountId);
        await organisations.SaveAsync(organisation, cancellationToken);
        return Unit.Value;
    }
}

public sealed class AddWorkspaceMemberHandler(
    IOrganisationRepository organisations,
    IWorkspaceRepository workspaces,
    IAccountDirectory accounts) : IRequestHandler<AddWorkspaceMemberCommand, Unit>
{
    public async Task<Unit> HandleAsync(AddWorkspaceMemberCommand command, CancellationToken cancellationToken = default)
    {
        var workspace = await workspaces.GetByIdAsync(command.WorkspaceId, cancellationToken);
        var organisation = workspace is null ? null : await organisations.GetByIdAsync(workspace.OrganisationId, cancellationToken);
        if (workspace is null || organisation is null || !organisation.IsAdministrator(command.AccountId))
        {
            throw new OrganisationAccessDeniedException();
        }

        if (!await accounts.ExistsAsync(command.MemberAccountId, cancellationToken))
        {
            throw new AccountNotFoundException();
        }

        if (!organisation.IsMember(command.MemberAccountId))
        {
            throw new ArgumentException("Workspace members must also be members of the containing Organisation.");
        }

        workspace.AddMember(command.MemberAccountId);
        await workspaces.SaveAsync(workspace, cancellationToken);
        return Unit.Value;
    }
}

public sealed class RemoveWorkspaceMemberHandler(IOrganisationRepository organisations, IWorkspaceRepository workspaces) : IRequestHandler<RemoveWorkspaceMemberCommand, bool>
{
    public async Task<bool> HandleAsync(
        RemoveWorkspaceMemberCommand command,
        CancellationToken cancellationToken = default)
    {
        var workspace = await workspaces.GetByIdAsync(command.WorkspaceId, cancellationToken);
        var organisation = workspace is null ? null : await organisations.GetByIdAsync(workspace.OrganisationId, cancellationToken);
        if (workspace is null || organisation is null || !organisation.IsAdministrator(command.AccountId))
        {
            throw new OrganisationAccessDeniedException();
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
    IOrganisationRepository organisations,
    IWorkspaceRepository workspaces,
    IProjectRepository projects,
    IAccountDirectory accounts) : IRequestHandler<SetProjectAccessCommand, Unit>
{
    public async Task<Unit> HandleAsync(SetProjectAccessCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command.AllowedAccountIds);
        var project = await projects.GetByIdAsync(command.ProjectId, cancellationToken);
        var workspace = project is null ? null : await workspaces.GetByIdAsync(project.WorkspaceId, cancellationToken);
        var organisation = workspace is null ? null : await organisations.GetByIdAsync(workspace.OrganisationId, cancellationToken);
        if (project is null || workspace is null || organisation is null || !organisation.IsAdministrator(command.AccountId))
        {
            throw new OrganisationAccessDeniedException();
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

                if (!organisation.IsMember(accountId) || !workspace.IsMember(accountId))
                {
                    throw new ArgumentException("Restricted Project access can only be granted to a member of its Workspace and Organisation.");
                }
            }

            project.RestrictAccessTo(command.AllowedAccountIds);
        }

        await projects.SaveAsync(project, cancellationToken);
        return Unit.Value;
    }
}
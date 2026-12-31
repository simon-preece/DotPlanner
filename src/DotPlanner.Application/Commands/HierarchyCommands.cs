using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Domain.Entities;
using DotPlanner.Domain.Enums;

namespace DotPlanner.Application.Commands;

public sealed record CreateOrganisationCommand(Guid AccountId, string Name) : IRequest<Organisation>;

public sealed record CreateWorkspaceCommand(Guid AccountId, Guid OrganisationId, string Name) : IRequest<Workspace>;

public sealed record CreateProjectCommand(Guid AccountId, Guid WorkspaceId, string Name) : IRequest<Project>;

public sealed class CreateOrganisationHandler(IOrganisationRepository organisations) : IRequestHandler<CreateOrganisationCommand, Organisation>
{
    public async Task<Organisation> HandleAsync(CreateOrganisationCommand command, CancellationToken cancellationToken = default)
    {
        var organisation = new Organisation(Guid.NewGuid(), command.Name);
        organisation.AddMember(command.AccountId, OrganisationRole.Administrator);
        await organisations.SaveAsync(organisation, cancellationToken);
        return organisation;
    }
}

public sealed class CreateWorkspaceHandler(IOrganisationRepository organisations, IWorkspaceRepository workspaces) : IRequestHandler<CreateWorkspaceCommand, Workspace>
{
    public async Task<Workspace> HandleAsync(
        CreateWorkspaceCommand command,
        CancellationToken cancellationToken = default)
    {
        var organisation = await organisations.GetByIdAsync(command.OrganisationId, cancellationToken);
        if (organisation is null || !organisation.IsAdministrator(command.AccountId))
        {
            throw new OrganisationAccessDeniedException();
        }

        var workspace = new Workspace(Guid.NewGuid(), organisation.Id, command.Name);
        workspace.AddMember(command.AccountId);
        await workspaces.SaveAsync(workspace, cancellationToken);
        return workspace;
    }
}

public sealed class CreateProjectHandler(
    IOrganisationRepository organisations,
    IWorkspaceRepository workspaces,
    IProjectRepository projects) : IRequestHandler<CreateProjectCommand, Project>
{
    public async Task<Project> HandleAsync(
        CreateProjectCommand command,
        CancellationToken cancellationToken = default)
    {
        var workspace = await workspaces.GetByIdAsync(command.WorkspaceId, cancellationToken);
        var organisation = workspace is null ? null : await organisations.GetByIdAsync(workspace.OrganisationId, cancellationToken);
        if (workspace is null || organisation is null || !organisation.IsMember(command.AccountId) || !workspace.IsMember(command.AccountId))
        {
            throw new ProjectAccessDeniedException();
        }

        var project = new Project(Guid.NewGuid(), workspace.Id, command.Name);
        await projects.SaveAsync(project, cancellationToken);
        return project;
    }
}
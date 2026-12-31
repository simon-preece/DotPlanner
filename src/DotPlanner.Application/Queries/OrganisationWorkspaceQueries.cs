using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Domain.Entities;

namespace DotPlanner.Application.Queries;

public sealed record GetMyOrganisationsQuery(Guid AccountId) : IRequest<IReadOnlyList<Organisation>>;

public sealed record GetOrganisationOverviewQuery(Guid AccountId, Guid OrganisationId) : IRequest<OrganisationOverview>;

public sealed record GetWorkspaceOverviewQuery(Guid AccountId, Guid WorkspaceId) : IRequest<WorkspaceOverview>;

public sealed record OrganisationOverview(Organisation Organisation, IReadOnlyList<Workspace> Workspaces);

public sealed record WorkspaceOverview(Workspace Workspace, IReadOnlyList<Project> Projects);

public sealed class GetMyOrganisationsHandler(IOrganisationRepository organisations) : IRequestHandler<GetMyOrganisationsQuery, IReadOnlyList<Organisation>>
{
    public Task<IReadOnlyList<Organisation>> HandleAsync(GetMyOrganisationsQuery query, CancellationToken cancellationToken = default) =>
        organisations.ListForMemberAsync(query.AccountId, cancellationToken);
}

public sealed class GetOrganisationOverviewHandler(IOrganisationRepository organisations, IWorkspaceRepository workspaces) : IRequestHandler<GetOrganisationOverviewQuery, OrganisationOverview>
{
    public async Task<OrganisationOverview> HandleAsync(
        GetOrganisationOverviewQuery query,
        CancellationToken cancellationToken = default)
    {
        var organisation = await organisations.GetByIdAsync(query.OrganisationId, cancellationToken);
        if (organisation is null || !organisation.IsMember(query.AccountId))
        {
            throw new ProjectAccessDeniedException();
        }

        var visibleWorkspaces = (await workspaces.ListByOrganisationAsync(query.OrganisationId, cancellationToken))
            .Where(workspace => workspace.IsMember(query.AccountId))
            .ToArray();
        return new OrganisationOverview(organisation, visibleWorkspaces);
    }
}

public sealed class GetWorkspaceOverviewHandler(
    IOrganisationRepository organisations,
    IWorkspaceRepository workspaces,
    IProjectRepository projects) : IRequestHandler<GetWorkspaceOverviewQuery, WorkspaceOverview>
{
    public async Task<WorkspaceOverview> HandleAsync(
        GetWorkspaceOverviewQuery query,
        CancellationToken cancellationToken = default)
    {
        var workspace = await workspaces.GetByIdAsync(query.WorkspaceId, cancellationToken);
        if (workspace is null)
        {
            throw new ProjectAccessDeniedException();
        }

        var organisation = await organisations.GetByIdAsync(workspace.OrganisationId, cancellationToken);
        if (organisation is null || !organisation.IsMember(query.AccountId) || !workspace.IsMember(query.AccountId))
        {
            throw new ProjectAccessDeniedException();
        }

        var visibleProjects = (await projects.ListByWorkspaceAsync(query.WorkspaceId, cancellationToken))
            .Where(project => project.CanBeViewedBy(query.AccountId, isWorkspaceMember: true))
            .ToArray();
        return new WorkspaceOverview(workspace, visibleProjects);
    }
}
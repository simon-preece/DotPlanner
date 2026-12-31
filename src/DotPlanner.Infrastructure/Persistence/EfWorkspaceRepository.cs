using DotPlanner.Application.Abstractions;
using DotPlanner.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DotPlanner.Infrastructure.Persistence;

public sealed class EfWorkspaceRepository(DotPlannerDbContext context) : IWorkspaceRepository
{
    public async Task<Workspace?> GetByIdAsync(Guid workspaceId, CancellationToken cancellationToken = default)
    {
        var record = await context.Workspaces
            .Include(workspace => workspace.Memberships)
            .SingleOrDefaultAsync(workspace => workspace.Id == workspaceId, cancellationToken);
        return record is null ? null : ToDomain(record);
    }

    public async Task<IReadOnlyList<Workspace>> ListByOrganisationAsync(Guid organisationId, CancellationToken cancellationToken = default)
    {
        var records = await context.Workspaces
            .Include(workspace => workspace.Memberships)
            .Where(workspace => workspace.OrganisationId == organisationId)
            .ToArrayAsync(cancellationToken);
        return records.Select(ToDomain).ToArray();
    }

    public async Task SaveAsync(Workspace workspace, CancellationToken cancellationToken = default)
    {
        var record = await context.Workspaces
            .Include(existing => existing.Memberships)
            .SingleOrDefaultAsync(existing => existing.Id == workspace.Id, cancellationToken);
        if (record is null)
        {
            record = new WorkspaceRecord
            {
                Id = workspace.Id,
                OrganisationId = workspace.OrganisationId,
                Name = workspace.Name
            };
            context.Workspaces.Add(record);
        }

        record.Name = workspace.Name;
        var memberAccountIds = workspace.MemberAccountIds.ToHashSet();
        foreach (var existing in record.Memberships.ToArray())
        {
            if (!memberAccountIds.Remove(existing.AccountId))
            {
                record.Memberships.Remove(existing);
            }
        }

        record.Memberships.AddRange(memberAccountIds.Select(accountId => new WorkspaceMembershipRecord
        {
            WorkspaceId = workspace.Id,
            AccountId = accountId
        }));
        await context.SaveChangesAsync(cancellationToken);
    }

    private static Workspace ToDomain(WorkspaceRecord record)
    {
        var workspace = new Workspace(record.Id, record.OrganisationId, record.Name);
        foreach (var membership in record.Memberships)
        {
            workspace.AddMember(membership.AccountId);
        }

        return workspace;
    }
}
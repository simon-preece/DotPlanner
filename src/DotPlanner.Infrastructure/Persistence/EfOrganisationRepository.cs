using DotPlanner.Application.Abstractions;
using DotPlanner.Domain.Entities;
using DotPlanner.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace DotPlanner.Infrastructure.Persistence;

public sealed class EfOrganisationRepository(DotPlannerDbContext context) : IOrganisationRepository
{
    public async Task<Organisation?> GetByIdAsync(Guid organisationId, CancellationToken cancellationToken = default)
    {
        var record = await context.Organisations
            .Include(organisation => organisation.Memberships)
            .SingleOrDefaultAsync(organisation => organisation.Id == organisationId, cancellationToken);
        return record is null ? null : ToDomain(record);
    }

    public async Task<IReadOnlyList<Organisation>> ListForMemberAsync(Guid accountId, CancellationToken cancellationToken = default)
    {
        var records = await context.Organisations
            .Include(organisation => organisation.Memberships)
            .Where(organisation => organisation.Memberships.Any(membership => membership.AccountId == accountId))
            .ToArrayAsync(cancellationToken);
        return records.Select(ToDomain).ToArray();
    }

    public async Task SaveAsync(Organisation organisation, CancellationToken cancellationToken = default)
    {
        var record = await context.Organisations
            .Include(existing => existing.Memberships)
            .SingleOrDefaultAsync(existing => existing.Id == organisation.Id, cancellationToken);
        if (record is null)
        {
            record = new OrganisationRecord { Id = organisation.Id, Name = organisation.Name };
            context.Organisations.Add(record);
        }

        record.Name = organisation.Name;
        var memberships = organisation.Memberships.ToDictionary(membership => membership.AccountId);
        foreach (var existing in record.Memberships.ToArray())
        {
            if (memberships.Remove(existing.AccountId, out var membership))
            {
                existing.Role = (int)membership.Role;
                existing.JoinedAt = membership.JoinedAt;
            }
            else
            {
                record.Memberships.Remove(existing);
            }
        }

        record.Memberships.AddRange(memberships.Values.Select(membership => new OrganisationMembershipRecord
        {
            OrganisationId = organisation.Id,
            AccountId = membership.AccountId,
            Role = (int)membership.Role,
            JoinedAt = membership.JoinedAt
        }));
        await context.SaveChangesAsync(cancellationToken);
    }

    private static Organisation ToDomain(OrganisationRecord record)
    {
        var organisation = new Organisation(record.Id, record.Name);
        foreach (var membership in record.Memberships)
        {
            var role = Enum.IsDefined(typeof(OrganisationRole), membership.Role)
                ? (OrganisationRole)membership.Role
                : OrganisationRole.Member;
            organisation.AddMembership(new OrganisationMembership(membership.AccountId, role, membership.JoinedAt));
        }

        return organisation;
    }
}
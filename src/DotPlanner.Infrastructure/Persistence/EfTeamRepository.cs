using DotPlanner.Application.Abstractions;
using DotPlanner.Domain.Entities;
using DotPlanner.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace DotPlanner.Infrastructure.Persistence;

public sealed class EfTeamRepository(DotPlannerDbContext context) : ITeamRepository
{
    public async Task<Team?> GetByIdAsync(Guid teamId, CancellationToken cancellationToken = default)
    {
        var record = await context.Teams
            .Include(team => team.Memberships)
            .SingleOrDefaultAsync(team => team.Id == teamId, cancellationToken);
        return record is null ? null : ToDomain(record);
    }

    public async Task<IReadOnlyList<Team>> ListForMemberAsync(Guid accountId, CancellationToken cancellationToken = default)
    {
        var records = await context.Teams
            .Include(team => team.Memberships)
            .Where(team => team.Memberships.Any(membership => membership.AccountId == accountId))
            .ToArrayAsync(cancellationToken);
        return records.Select(ToDomain).ToArray();
    }

    public async Task SaveAsync(Team team, CancellationToken cancellationToken = default)
    {
        var record = await context.Teams
            .Include(existing => existing.Memberships)
            .SingleOrDefaultAsync(existing => existing.Id == team.Id, cancellationToken);
        if (record is null)
        {
            record = new TeamRecord { Id = team.Id, Name = team.Name };
            context.Teams.Add(record);
        }

        record.Name = team.Name;
        var memberships = team.Memberships.ToDictionary(membership => membership.AccountId);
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

        record.Memberships.AddRange(memberships.Values.Select(membership => new TeamMembershipRecord
        {
            TeamId = team.Id,
            AccountId = membership.AccountId,
            Role = (int)membership.Role,
            JoinedAt = membership.JoinedAt
        }));
        await context.SaveChangesAsync(cancellationToken);
    }

    private static Team ToDomain(TeamRecord record)
    {
        var team = new Team(record.Id, record.Name);
        foreach (var membership in record.Memberships)
        {
            var role = Enum.IsDefined(typeof(TeamRole), membership.Role)
                ? (TeamRole)membership.Role
                : TeamRole.Member;
            team.AddMembership(new TeamMembership(membership.AccountId, role, membership.JoinedAt));
        }

        return team;
    }
}
using DotPlanner.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace DotPlanner.Infrastructure.Persistence;

public sealed class EfAccountDirectory(DotPlannerDbContext context) : IAccountDirectory
{
    public Task<bool> ExistsAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        context.Users.AnyAsync(user => user.Id == accountId, cancellationToken);
}
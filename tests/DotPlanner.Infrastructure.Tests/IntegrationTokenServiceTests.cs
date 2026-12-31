using DotPlanner.Application.Integrations;
using DotPlanner.Domain.Enums;
using DotPlanner.Infrastructure.Identity;
using DotPlanner.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DotPlanner.Infrastructure.Tests;

public sealed class IntegrationTokenServiceTests
{
    [Fact]
    public async Task TokenIsStoredAsAHashAndCanBeValidatedAndRevoked()
    {
        var accountId = Guid.NewGuid();
        var organisationId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<TestDatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new TestDatabaseContext(options);
        context.Users.Add(new ApplicationUser { Id = accountId, UserName = "admin@example.test" });
        context.Organisations.Add(new OrganisationRecord
        {
            Id = organisationId,
            Name = "Organisation",
            Memberships =
            [
                new OrganisationMembershipRecord
                {
                    OrganisationId = organisationId,
                    AccountId = accountId,
                    Role = (int)OrganisationRole.Administrator,
                    JoinedAt = DateTimeOffset.UtcNow
                }
            ]
        });
        await context.SaveChangesAsync();

        var service = new EfIntegrationTokenService(context, new EfOrganisationRepository(context));
        var issued = await service.IssueAsync(
            organisationId,
            accountId,
            "Automation",
            IntegrationTokenPermissions.TaskRead | IntegrationTokenPermissions.TaskWrite);
        var storedToken = await context.IntegrationTokens.SingleAsync(token => token.Id == issued.Token.Id);

        Assert.StartsWith("dpt_", issued.Secret);
        Assert.Equal(64, storedToken.TokenHash.Length);
        Assert.NotEqual(issued.Secret, storedToken.TokenHash);
        Assert.NotNull(await service.ValidateAsync(issued.Secret));
        Assert.Null(await service.ValidateAsync(issued.Secret + "invalid"));

        Assert.True(await service.RevokeAsync(organisationId, issued.Token.Id));
        Assert.Null(await service.ValidateAsync(issued.Secret));
    }

    private sealed class TestDatabaseContext(DbContextOptions<TestDatabaseContext> options) : DotPlannerDbContext(options);
}
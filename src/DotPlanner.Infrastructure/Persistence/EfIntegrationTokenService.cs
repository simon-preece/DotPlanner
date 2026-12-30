using System.Security.Cryptography;
using System.Text;
using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Integrations;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace DotPlanner.Infrastructure.Persistence;

public sealed class EfIntegrationTokenService(DotPlannerDbContext context, ITeamRepository teams)
    : IIntegrationTokenService
{
    private const string TokenPrefix = "dpt_";

    public async Task<IssuedIntegrationToken> IssueAsync(
        Guid teamId,
        Guid createdByAccountId,
        string name,
        IntegrationTokenPermissions permissions,
        CancellationToken cancellationToken = default)
    {
        var secret = TokenPrefix + WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var now = DateTimeOffset.UtcNow;
        var record = new IntegrationTokenRecord
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            CreatedByAccountId = createdByAccountId,
            Name = name,
            TokenHash = Hash(secret),
            Permissions = (int)permissions,
            CreatedAt = now
        };
        context.IntegrationTokens.Add(record);
        await context.SaveChangesAsync(cancellationToken);

        return new IssuedIntegrationToken(ToSummary(record), secret);
    }

    public async Task<ValidatedIntegrationToken?> ValidateAsync(
        string secret,
        CancellationToken cancellationToken = default)
    {
        if (secret is null ||
            secret.Length != 47 ||
            !secret.StartsWith(TokenPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var hash = Hash(secret);
        var record = await context.IntegrationTokens.AsNoTracking()
            .SingleOrDefaultAsync(token => token.TokenHash == hash && token.RevokedAt == null, cancellationToken);
        if (record is null)
        {
            return null;
        }

        var team = await teams.GetByIdAsync(record.TeamId, cancellationToken);
        if (team is null || !team.IsMember(record.CreatedByAccountId))
        {
            return null;
        }

        return new ValidatedIntegrationToken(
            record.Id,
            record.TeamId,
            record.CreatedByAccountId,
            record.Name,
            (IntegrationTokenPermissions)record.Permissions);
    }

    public async Task<IReadOnlyList<IntegrationTokenSummary>> ListForTeamAsync(
        Guid teamId,
        CancellationToken cancellationToken = default)
    {
        var records = await context.IntegrationTokens.AsNoTracking()
            .Where(token => token.TeamId == teamId)
            .OrderBy(token => token.CreatedAt)
            .ToArrayAsync(cancellationToken);
        return records.Select(ToSummary).ToArray();
    }

    public async Task<bool> RevokeAsync(
        Guid teamId,
        Guid tokenId,
        CancellationToken cancellationToken = default)
    {
        var record = await context.IntegrationTokens
            .SingleOrDefaultAsync(token => token.TeamId == teamId && token.Id == tokenId, cancellationToken);
        if (record is null)
        {
            return false;
        }

        record.RevokedAt ??= DateTimeOffset.UtcNow;
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static IntegrationTokenSummary ToSummary(IntegrationTokenRecord record) =>
        new(
            record.Id,
            record.TeamId,
            record.CreatedByAccountId,
            record.Name,
            (IntegrationTokenPermissions)record.Permissions,
            record.CreatedAt,
            record.RevokedAt);

    private static string Hash(string secret) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
}
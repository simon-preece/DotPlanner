using System.Security.Claims;
using System.Text.Encodings.Web;
using DotPlanner.Application.Integrations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DotPlanner.Infrastructure.Authentication;

public static class IntegrationTokenDefaults
{
    public const string Scheme = "DotPlannerIntegrationToken";
    public const string TokenIdClaim = "dotplanner_token_id";
    public const string OrganisationIdClaim = "dotplanner_organisation_id";
    public const string PermissionsClaim = "dotplanner_token_permissions";
}

public sealed class IntegrationTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IIntegrationTokenService tokens)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var authorization = Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(authorization) ||
            !authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var secret = authorization["Bearer ".Length..].Trim();
        var token = await tokens.ValidateAsync(secret, Context.RequestAborted);
        if (token is null)
        {
            return AuthenticateResult.Fail("The integration token is invalid or revoked.");
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, token.CreatedByAccountId.ToString()),
            new Claim(ClaimTypes.Name, token.Name),
            new Claim(IntegrationTokenDefaults.TokenIdClaim, token.Id.ToString()),
            new Claim(IntegrationTokenDefaults.OrganisationIdClaim, token.OrganisationId.ToString()),
            new Claim(IntegrationTokenDefaults.PermissionsClaim, ((int)token.Permissions).ToString())
        };
        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }
}
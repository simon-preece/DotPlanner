using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Commands;
using DotPlanner.Application.Queries;
using Microsoft.AspNetCore.Authorization;

namespace DotPlanner.Web.Endpoints;

public static partial class ApiEndpointRegistration
{
    private static void MapIntegrationTokenEndpoints(IEndpointRouteBuilder endpoints)
    {
        var tokenRoutes = endpoints.MapGroup("/api/v1/organisations/{organisationId:guid}/integration-tokens")
            .RequireAuthorization("LocalAccount");
        tokenRoutes.MapGet("/", async (
            Guid organisationId,
            HttpContext context,
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
                Results.Ok(await mediator.Send(new ListIntegrationTokensQuery(accountId, organisationId), context.RequestAborted)));
        });
        tokenRoutes.MapPost("/", async (
            Guid organisationId,
            IssueIntegrationTokenRequest request,
            HttpContext context,
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                var issued = await mediator.Send(
                    new IssueIntegrationTokenCommand(accountId, organisationId, request.Name, request.Permissions),
                    context.RequestAborted);
                context.Response.Headers.CacheControl = "no-store";
                return Results.Created($"/api/v1/organisations/{organisationId}/integration-tokens/{issued.Token.Id}", issued);
            });
        });
        tokenRoutes.MapPost("/{tokenId:guid}/revoke", async (
            Guid organisationId,
            Guid tokenId,
            HttpContext context,
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                var revoked = await mediator.Send(
                    new RevokeIntegrationTokenCommand(accountId, organisationId, tokenId),
                    context.RequestAborted);
                return revoked ? Results.NoContent() : Results.NotFound();
            });
        });
    }
}
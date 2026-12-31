using System.Globalization;
using System.Security.Claims;
using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Application.Integrations;
using DotPlanner.Application.Queries;
using DotPlanner.Domain.Entities;
using DotPlanner.Infrastructure.Authentication;

namespace DotPlanner.Web.Endpoints;

public static partial class ApiEndpointRegistration
{
    private static Guid? GetAccountId(HttpContext context)
    {
        var identity = GetTokenIdentity(context) ?? context.User.Identities.FirstOrDefault(candidate => candidate.IsAuthenticated);
        return Guid.TryParse(identity?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var accountId)
            ? accountId
            : null;
    }

    private static bool HasPermission(HttpContext context, IntegrationTokenPermissions permission)
    {
        var identity = GetTokenIdentity(context);
        if (identity is null)
        {
            return true;
        }

        return int.TryParse(
                identity.FindFirst(IntegrationTokenDefaults.PermissionsClaim)?.Value,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var permissions) &&
            (((IntegrationTokenPermissions)permissions & permission) == permission);
    }

    private static Guid? GetTokenOrganisationId(HttpContext context)
    {
        var value = GetTokenIdentity(context)?.FindFirst(IntegrationTokenDefaults.OrganisationIdClaim)?.Value;
        return Guid.TryParse(value, out var organisationId) ? organisationId : null;
    }

    private static bool TokenAllowsOrganisation(HttpContext context, Guid organisationId) =>
        GetTokenIdentity(context) is null || GetTokenOrganisationId(context) == organisationId;

    private static async Task<bool> TokenAllowsProjectAsync(
        HttpContext context,
        Guid projectId,
        IMediator mediator)
    {
        if (GetTokenIdentity(context) is null)
        {
            return true;
        }

        if (GetAccountId(context) is not { } accountId)
        {
            return false;
        }

        try
        {
            var view = await mediator.Send(new GetProjectBoardQuery(accountId, projectId), context.RequestAborted);
            return TokenAllowsOrganisation(context, view.OrganisationId);
        }
        catch (ProjectAccessDeniedException)
        {
            return false;
        }
    }

    private static ClaimsIdentity? GetTokenIdentity(HttpContext context) =>
        context.User.Identities.FirstOrDefault(identity =>
            identity.AuthenticationType == IntegrationTokenDefaults.Scheme &&
            identity.HasClaim(claim => claim.Type == IntegrationTokenDefaults.TokenIdClaim));

    private static OrganisationApiModel ToApiModel(Organisation organisation) => new(organisation.Id, organisation.Name);

    private static WorkspaceApiModel ToApiModel(Workspace workspace) => new(workspace.Id, workspace.OrganisationId, workspace.Name);

    private static ProjectApiModel ToApiModel(Project project) => new(project.Id, project.WorkspaceId, project.Name);

    private static TaskApiModel ToApiModel(TaskItem task) =>
        new(task.Id, task.Title, task.Description, task.AssigneeAccountId, task.Column, task.CreatedAt);

    private static ProjectBoardApiModel ToApiModel(ProjectBoardView view) =>
        new(
            view.Project.Id,
            view.Project.Name,
            Board.Columns,
            view.Board.Tasks.Select(ToApiModel).ToArray());

    private static async Task<IResult> ExecuteSafely(Func<Task<IResult>> action)
    {
        try
        {
            return await action();
        }
        catch (Exception exception) when (
            exception is ProjectAccessDeniedException or OrganisationAccessDeniedException or AccountNotFoundException or KeyNotFoundException)
        {
            return Results.NotFound();
        }
        catch (ArgumentException exception)
        {
            return Results.BadRequest(new { error = exception.Message });
        }
    }
}
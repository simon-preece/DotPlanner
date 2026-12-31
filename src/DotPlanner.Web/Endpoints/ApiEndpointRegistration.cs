using System.Globalization;
using System.Security.Claims;
using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Application.Commands;
using DotPlanner.Application.Integrations;
using DotPlanner.Application.Queries;
using DotPlanner.Domain.Entities;
using DotPlanner.Domain.Enums;
using DotPlanner.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace DotPlanner.Web.Endpoints;

public sealed record CreateOrganisationRequest(string Name);

public sealed record CreateWorkspaceRequest(string Name);

public sealed record CreateProjectRequest(string Name);

public sealed record CreateTaskRequest(string Title, string? Description = null, Guid? AssigneeAccountId = null);

public sealed record AddMemberRequest(Guid AccountId);

public sealed record ProjectAccessRequest(bool Restricted, IReadOnlyList<Guid> AllowedAccountIds);

public sealed record MoveTaskRequest(WorkflowColumn Column);

public sealed record AssignTaskRequest(Guid? AssigneeAccountId);

public sealed record OrganisationApiModel(Guid Id, string Name);

public sealed record WorkspaceApiModel(Guid Id, Guid OrganisationId, string Name);

public sealed record ProjectApiModel(Guid Id, Guid WorkspaceId, string Name);

public sealed record TaskApiModel(
    Guid Id,
    string Title,
    string Description,
    Guid? AssigneeAccountId,
    WorkflowColumn Column,
    DateTimeOffset CreatedAt);

public sealed record ProjectBoardApiModel(
    Guid ProjectId,
    string ProjectName,
    IReadOnlyList<WorkflowColumn> Columns,
    IReadOnlyList<TaskApiModel> Tasks);

public static class ApiEndpointRegistration
{
    public static IEndpointRouteBuilder MapDotPlannerApi(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1").RequireAuthorization("ApiAccess");

        api.MapGet("/organisations", async (HttpContext context, IOrganisationRepository organisations) =>
        {
            var accountId = GetAccountId(context);
            if (accountId is null)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.OrganisationRead))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            var tokenOrganisationId = GetTokenOrganisationId(context);
            var memberOrganisations = await organisations.ListForMemberAsync(accountId.Value, context.RequestAborted);
            return Results.Ok(memberOrganisations
                .Where(organisation => tokenOrganisationId is null || organisation.Id == tokenOrganisationId)
                .Select(organisation => new OrganisationApiModel(organisation.Id, organisation.Name)));
        });

        api.MapGet("/organisations/{organisationId:guid}", async (
            Guid organisationId,
            HttpContext context,
            GetOrganisationOverviewHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.OrganisationRead))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (!TokenAllowsOrganisation(context, organisationId))
            {
                return Results.NotFound();
            }

            return await ExecuteSafely(async () =>
            {
                var overview = await handler.HandleAsync(accountId, organisationId, context.RequestAborted);
                return Results.Ok(new
                {
                    Organisation = new OrganisationApiModel(overview.Organisation.Id, overview.Organisation.Name),
                    Workspaces = overview.Workspaces.Select(ToApiModel)
                });
            });
        });

        api.MapPost("/organisations", async (
            CreateOrganisationRequest request,
            HttpContext context,
            CreateOrganisationHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                var organisation = await handler.HandleAsync(new CreateOrganisationCommand(accountId, request.Name), context.RequestAborted);
                return Results.Created($"/api/v1/organisations/{organisation.Id}", new OrganisationApiModel(organisation.Id, organisation.Name));
            });
        }).RequireAuthorization("LocalAccount");

        api.MapPost("/organisations/{organisationId:guid}/members", async (
            Guid organisationId,
            AddMemberRequest request,
            HttpContext context,
            AddOrganisationMemberHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                await handler.HandleAsync(
                    new AddOrganisationMemberCommand(accountId, organisationId, request.AccountId),
                    context.RequestAborted);
                return Results.NoContent();
            });
        }).RequireAuthorization("LocalAccount");

        api.MapPost("/organisations/{organisationId:guid}/workspaces", async (
            Guid organisationId,
            CreateWorkspaceRequest request,
            HttpContext context,
            CreateWorkspaceHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                var workspace = await handler.HandleAsync(
                    new CreateWorkspaceCommand(accountId, organisationId, request.Name),
                    context.RequestAborted);
                return Results.Created($"/api/v1/workspaces/{workspace.Id}", ToApiModel(workspace));
            });
        }).RequireAuthorization("LocalAccount");

        api.MapGet("/workspaces/{workspaceId:guid}", async (
            Guid workspaceId,
            HttpContext context,
            IWorkspaceRepository workspaces,
            GetWorkspaceOverviewHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.WorkspaceRead))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (!await TokenAllowsWorkspaceAsync(context, workspaceId, workspaces))
            {
                return Results.NotFound();
            }

            return await ExecuteSafely(async () =>
            {
                var overview = await handler.HandleAsync(accountId, workspaceId, context.RequestAborted);
                return Results.Ok(new
                {
                    Workspace = ToApiModel(overview.Workspace),
                    Projects = overview.Projects.Select(ToApiModel)
                });
            });
        });

        api.MapPost("/workspaces/{workspaceId:guid}/members", async (
            Guid workspaceId,
            AddMemberRequest request,
            HttpContext context,
            AddWorkspaceMemberHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                await handler.HandleAsync(
                    new AddWorkspaceMemberCommand(accountId, workspaceId, request.AccountId),
                    context.RequestAborted);
                return Results.NoContent();
            });
        }).RequireAuthorization("LocalAccount");

        api.MapDelete("/workspaces/{workspaceId:guid}/members/{memberAccountId:guid}", async (
            Guid workspaceId,
            Guid memberAccountId,
            HttpContext context,
            RemoveWorkspaceMemberHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                var removed = await handler.HandleAsync(
                    new RemoveWorkspaceMemberCommand(accountId, workspaceId, memberAccountId),
                    context.RequestAborted);
                return removed ? Results.NoContent() : Results.NotFound();
            });
        }).RequireAuthorization("LocalAccount");

        api.MapPost("/workspaces/{workspaceId:guid}/projects", async (
            Guid workspaceId,
            CreateProjectRequest request,
            HttpContext context,
            CreateProjectHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                var project = await handler.HandleAsync(
                    new CreateProjectCommand(accountId, workspaceId, request.Name),
                    context.RequestAborted);
                return Results.Created($"/api/v1/projects/{project.Id}/board", ToApiModel(project));
            });
        }).RequireAuthorization("LocalAccount");

        api.MapPut("/projects/{projectId:guid}/access", async (
            Guid projectId,
            ProjectAccessRequest request,
            HttpContext context,
            SetProjectAccessHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                await handler.HandleAsync(
                    new SetProjectAccessCommand(
                        accountId,
                        projectId,
                        request.Restricted,
                        request.AllowedAccountIds ?? Array.Empty<Guid>()),
                    context.RequestAborted);
                return Results.NoContent();
            });
        }).RequireAuthorization("LocalAccount");

        api.MapGet("/projects/{projectId:guid}/board", async (
            Guid projectId,
            HttpContext context,
            IProjectRepository projects,
            IWorkspaceRepository workspaces,
            GetProjectBoardHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(
                    context,
                    IntegrationTokenPermissions.ProjectRead | IntegrationTokenPermissions.TaskRead))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (!await TokenAllowsProjectAsync(context, projectId, projects, workspaces))
            {
                return Results.NotFound();
            }

            return await ExecuteSafely(async () =>
            {
                var view = await handler.HandleAsync(accountId, projectId, context.RequestAborted);
                return Results.Ok(ToApiModel(view));
            });
        });

        api.MapGet("/projects/{projectId:guid}/tasks", async (
            Guid projectId,
            HttpContext context,
            IProjectRepository projects,
            IWorkspaceRepository workspaces,
            GetProjectBoardHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.TaskRead))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (!await TokenAllowsProjectAsync(context, projectId, projects, workspaces))
            {
                return Results.NotFound();
            }

            return await ExecuteSafely(async () =>
            {
                var view = await handler.HandleAsync(accountId, projectId, context.RequestAborted);
                return Results.Ok(view.Board.Tasks.Select(ToApiModel));
            });
        });

        api.MapGet("/me/tasks", async (HttpContext context, GetMyTasksHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.TaskRead))
            {
                return Results.Forbid();
            }

            var tasks = await handler.HandleAsync(accountId, context.RequestAborted);
            var tokenOrganisationId = GetTokenOrganisationId(context);
            return Results.Ok(tasks.Where(task => tokenOrganisationId is null || task.OrganisationId == tokenOrganisationId));
        });

        api.MapPost("/projects/{projectId:guid}/tasks", async (
            Guid projectId,
            CreateTaskRequest request,
            HttpContext context,
            IProjectRepository projects,
            IWorkspaceRepository workspaces,
            CreateTaskHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.TaskWrite))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (!await TokenAllowsProjectAsync(context, projectId, projects, workspaces))
            {
                return Results.NotFound();
            }

            return await ExecuteSafely(async () =>
            {
                var task = await handler.HandleAsync(
                    new CreateTaskCommand(accountId, projectId, request.Title, request.Description, request.AssigneeAccountId),
                    context.RequestAborted);
                context.Response.Headers.CacheControl = "no-store";
                return Results.Created($"/api/v1/projects/{projectId}/tasks/{task.Id}", ToApiModel(task));
            });
        });

        api.MapPatch("/projects/{projectId:guid}/tasks/{taskId:guid}/column", async (
            Guid projectId,
            Guid taskId,
            MoveTaskRequest request,
            HttpContext context,
            IProjectRepository projects,
            IWorkspaceRepository workspaces,
            MoveTaskHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.TaskWrite))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (!await TokenAllowsProjectAsync(context, projectId, projects, workspaces))
            {
                return Results.NotFound();
            }

            return await ExecuteSafely(async () =>
            {
                await handler.HandleAsync(
                    new MoveTaskCommand(accountId, projectId, taskId, request.Column),
                    context.RequestAborted);
                return Results.NoContent();
            });
        });

        api.MapPatch("/projects/{projectId:guid}/tasks/{taskId:guid}/assignee", async (
            Guid projectId,
            Guid taskId,
            AssignTaskRequest request,
            HttpContext context,
            IProjectRepository projects,
            IWorkspaceRepository workspaces,
            AssignTaskHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.TaskWrite))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (!await TokenAllowsProjectAsync(context, projectId, projects, workspaces))
            {
                return Results.NotFound();
            }

            return await ExecuteSafely(async () =>
            {
                await handler.HandleAsync(
                    new AssignTaskCommand(accountId, projectId, taskId, request.AssigneeAccountId),
                    context.RequestAborted);
                return Results.NoContent();
            });
        });

        var tokenRoutes = endpoints.MapGroup("/api/v1/organisations/{organisationId:guid}/integration-tokens")
            .RequireAuthorization("LocalAccount");
        tokenRoutes.MapGet("/", async (
            Guid organisationId,
            HttpContext context,
            ListIntegrationTokensHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
                Results.Ok(await handler.HandleAsync(accountId, organisationId, context.RequestAborted)));
        });
        tokenRoutes.MapPost("/", async (
            Guid organisationId,
            IssueIntegrationTokenRequest request,
            HttpContext context,
            IssueIntegrationTokenHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                var issued = await handler.HandleAsync(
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
            RevokeIntegrationTokenHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                var revoked = await handler.HandleAsync(
                    new RevokeIntegrationTokenCommand(accountId, organisationId, tokenId),
                    context.RequestAborted);
                return revoked ? Results.NoContent() : Results.NotFound();
            });
        });

        return endpoints;
    }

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

    private static async Task<bool> TokenAllowsWorkspaceAsync(
        HttpContext context,
        Guid workspaceId,
        IWorkspaceRepository workspaces)
    {
        var tokenOrganisationId = GetTokenOrganisationId(context);
        if (GetTokenIdentity(context) is null)
        {
            return true;
        }

        var workspace = await workspaces.GetByIdAsync(workspaceId, context.RequestAborted);
        return workspace is not null && workspace.OrganisationId == tokenOrganisationId;
    }

    private static async Task<bool> TokenAllowsProjectAsync(
        HttpContext context,
        Guid projectId,
        IProjectRepository projects,
        IWorkspaceRepository workspaces)
    {
        var tokenOrganisationId = GetTokenOrganisationId(context);
        if (GetTokenIdentity(context) is null)
        {
            return true;
        }

        var project = await projects.GetByIdAsync(projectId, context.RequestAborted);
        if (project is null)
        {
            return false;
        }

        var workspace = await workspaces.GetByIdAsync(project.WorkspaceId, context.RequestAborted);
        return workspace is not null && workspace.OrganisationId == tokenOrganisationId;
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

public sealed record IssueIntegrationTokenRequest(string Name, IntegrationTokenPermissions Permissions);
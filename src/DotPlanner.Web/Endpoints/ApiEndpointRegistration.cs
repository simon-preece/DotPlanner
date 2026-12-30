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

public sealed record CreateTeamRequest(string Name);

public sealed record CreateWorkspaceRequest(string Name);

public sealed record CreateProjectRequest(string Name);

public sealed record CreateTaskRequest(string Title, string? Description = null, Guid? AssigneeAccountId = null);

public sealed record AddMemberRequest(Guid AccountId);

public sealed record ProjectAccessRequest(bool Restricted, IReadOnlyList<Guid> AllowedAccountIds);

public sealed record MoveTaskRequest(WorkflowColumn Column);

public sealed record AssignTaskRequest(Guid? AssigneeAccountId);

public sealed record TeamApiModel(Guid Id, string Name);

public sealed record WorkspaceApiModel(Guid Id, Guid TeamId, string Name);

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

        api.MapGet("/teams", async (HttpContext context, ITeamRepository teams) =>
        {
            var accountId = GetAccountId(context);
            if (accountId is null)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.TeamRead))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            var tokenTeamId = GetTokenTeamId(context);
            var memberTeams = await teams.ListForMemberAsync(accountId.Value, context.RequestAborted);
            return Results.Ok(memberTeams
                .Where(team => tokenTeamId is null || team.Id == tokenTeamId)
                .Select(team => new TeamApiModel(team.Id, team.Name)));
        });

        api.MapGet("/teams/{teamId:guid}", async (
            Guid teamId,
            HttpContext context,
            GetTeamOverviewHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.TeamRead))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (!TokenAllowsTeam(context, teamId))
            {
                return Results.NotFound();
            }

            return await ExecuteSafely(async () =>
            {
                var overview = await handler.HandleAsync(accountId, teamId, context.RequestAborted);
                return Results.Ok(new
                {
                    Team = new TeamApiModel(overview.Team.Id, overview.Team.Name),
                    Workspaces = overview.Workspaces.Select(ToApiModel)
                });
            });
        });

        api.MapPost("/teams", async (
            CreateTeamRequest request,
            HttpContext context,
            CreateTeamHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                var team = await handler.HandleAsync(new CreateTeamCommand(accountId, request.Name), context.RequestAborted);
                return Results.Created($"/api/v1/teams/{team.Id}", new TeamApiModel(team.Id, team.Name));
            });
        }).RequireAuthorization("LocalAccount");

        api.MapPost("/teams/{teamId:guid}/members", async (
            Guid teamId,
            AddMemberRequest request,
            HttpContext context,
            AddTeamMemberHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                await handler.HandleAsync(
                    new AddTeamMemberCommand(accountId, teamId, request.AccountId),
                    context.RequestAborted);
                return Results.NoContent();
            });
        }).RequireAuthorization("LocalAccount");

        api.MapPost("/teams/{teamId:guid}/workspaces", async (
            Guid teamId,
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
                    new CreateWorkspaceCommand(accountId, teamId, request.Name),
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
            var tokenTeamId = GetTokenTeamId(context);
            return Results.Ok(tasks.Where(task => tokenTeamId is null || task.TeamId == tokenTeamId));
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

        var tokenRoutes = endpoints.MapGroup("/api/v1/teams/{teamId:guid}/integration-tokens")
            .RequireAuthorization("LocalAccount");
        tokenRoutes.MapGet("/", async (
            Guid teamId,
            HttpContext context,
            ListIntegrationTokensHandler handler) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
                Results.Ok(await handler.HandleAsync(accountId, teamId, context.RequestAborted)));
        });
        tokenRoutes.MapPost("/", async (
            Guid teamId,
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
                    new IssueIntegrationTokenCommand(accountId, teamId, request.Name, request.Permissions),
                    context.RequestAborted);
                context.Response.Headers.CacheControl = "no-store";
                return Results.Created($"/api/v1/teams/{teamId}/integration-tokens/{issued.Token.Id}", issued);
            });
        });
        tokenRoutes.MapPost("/{tokenId:guid}/revoke", async (
            Guid teamId,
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
                    new RevokeIntegrationTokenCommand(accountId, teamId, tokenId),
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

    private static Guid? GetTokenTeamId(HttpContext context)
    {
        var value = GetTokenIdentity(context)?.FindFirst(IntegrationTokenDefaults.TeamIdClaim)?.Value;
        return Guid.TryParse(value, out var teamId) ? teamId : null;
    }

    private static bool TokenAllowsTeam(HttpContext context, Guid teamId) =>
        GetTokenIdentity(context) is null || GetTokenTeamId(context) == teamId;

    private static async Task<bool> TokenAllowsWorkspaceAsync(
        HttpContext context,
        Guid workspaceId,
        IWorkspaceRepository workspaces)
    {
        var tokenTeamId = GetTokenTeamId(context);
        if (GetTokenIdentity(context) is null)
        {
            return true;
        }

        var workspace = await workspaces.GetByIdAsync(workspaceId, context.RequestAborted);
        return workspace is not null && workspace.TeamId == tokenTeamId;
    }

    private static async Task<bool> TokenAllowsProjectAsync(
        HttpContext context,
        Guid projectId,
        IProjectRepository projects,
        IWorkspaceRepository workspaces)
    {
        var tokenTeamId = GetTokenTeamId(context);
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
        return workspace is not null && workspace.TeamId == tokenTeamId;
    }

    private static ClaimsIdentity? GetTokenIdentity(HttpContext context) =>
        context.User.Identities.FirstOrDefault(identity =>
            identity.AuthenticationType == IntegrationTokenDefaults.Scheme &&
            identity.HasClaim(claim => claim.Type == IntegrationTokenDefaults.TokenIdClaim));

    private static TeamApiModel ToApiModel(Team team) => new(team.Id, team.Name);

    private static WorkspaceApiModel ToApiModel(Workspace workspace) => new(workspace.Id, workspace.TeamId, workspace.Name);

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
            exception is ProjectAccessDeniedException or TeamAccessDeniedException or AccountNotFoundException or KeyNotFoundException)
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
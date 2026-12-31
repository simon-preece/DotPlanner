using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Commands;
using DotPlanner.Application.Integrations;
using DotPlanner.Application.Queries;
using Microsoft.AspNetCore.Authorization;

namespace DotPlanner.Web.Endpoints;

public static partial class ApiEndpointRegistration
{
    public static IEndpointRouteBuilder MapDotPlannerApi(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1").RequireAuthorization("ApiAccess");

        api.MapGet("/organisations", async (HttpContext context, IMediator mediator) =>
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

            var memberOrganisations = await mediator.Send(new GetMyOrganisationsQuery(accountId.Value), context.RequestAborted);
            return Results.Ok(memberOrganisations
                .Where(organisation => TokenAllowsOrganisation(context, organisation.Id))
                .Select(organisation => new OrganisationApiModel(organisation.Id, organisation.Name)));
        });

        api.MapGet("/organisations/{organisationId:guid}", async (
            Guid organisationId,
            HttpContext context,
            IMediator mediator) =>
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
                var overview = await mediator.Send(new GetOrganisationOverviewQuery(accountId, organisationId), context.RequestAborted);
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
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                var organisation = await mediator.Send(new CreateOrganisationCommand(accountId, request.Name), context.RequestAborted);
                return Results.Created($"/api/v1/organisations/{organisation.Id}", new OrganisationApiModel(organisation.Id, organisation.Name));
            });
        }).RequireAuthorization("LocalAccount");

        api.MapPost("/organisations/{organisationId:guid}/members", async (
            Guid organisationId,
            AddMemberRequest request,
            HttpContext context,
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                await mediator.Send(
                    new AddOrganisationMemberCommand(accountId, organisationId, request.AccountId),
                    context.RequestAborted);
                return Results.NoContent();
            });
        }).RequireAuthorization("LocalAccount");

        api.MapPost("/organisations/{organisationId:guid}/workspaces", async (
            Guid organisationId,
            CreateWorkspaceRequest request,
            HttpContext context,
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                var workspace = await mediator.Send(
                    new CreateWorkspaceCommand(accountId, organisationId, request.Name),
                    context.RequestAborted);
                return Results.Created($"/api/v1/workspaces/{workspace.Id}", ToApiModel(workspace));
            });
        }).RequireAuthorization("LocalAccount");

        api.MapGet("/workspaces/{workspaceId:guid}", async (
            Guid workspaceId,
            HttpContext context,
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.WorkspaceRead))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            return await ExecuteSafely(async () =>
            {
                var overview = await mediator.Send(new GetWorkspaceOverviewQuery(accountId, workspaceId), context.RequestAborted);
                if (!TokenAllowsOrganisation(context, overview.Workspace.OrganisationId))
                {
                    return Results.NotFound();
                }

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
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                await mediator.Send(
                    new AddWorkspaceMemberCommand(accountId, workspaceId, request.AccountId),
                    context.RequestAborted);
                return Results.NoContent();
            });
        }).RequireAuthorization("LocalAccount");

        api.MapDelete("/workspaces/{workspaceId:guid}/members/{memberAccountId:guid}", async (
            Guid workspaceId,
            Guid memberAccountId,
            HttpContext context,
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                var removed = await mediator.Send(
                    new RemoveWorkspaceMemberCommand(accountId, workspaceId, memberAccountId),
                    context.RequestAborted);
                return removed ? Results.NoContent() : Results.NotFound();
            });
        }).RequireAuthorization("LocalAccount");

        api.MapPost("/workspaces/{workspaceId:guid}/projects", async (
            Guid workspaceId,
            CreateProjectRequest request,
            HttpContext context,
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                var project = await mediator.Send(
                    new CreateProjectCommand(accountId, workspaceId, request.Name),
                    context.RequestAborted);
                return Results.Created($"/api/v1/projects/{project.Id}/board", ToApiModel(project));
            });
        }).RequireAuthorization("LocalAccount");

        api.MapPut("/projects/{projectId:guid}/access", async (
            Guid projectId,
            ProjectAccessRequest request,
            HttpContext context,
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            return await ExecuteSafely(async () =>
            {
                await mediator.Send(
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
            IMediator mediator) =>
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

            return await ExecuteSafely(async () =>
            {
                var view = await mediator.Send(new GetProjectBoardQuery(accountId, projectId), context.RequestAborted);
                if (!TokenAllowsOrganisation(context, view.OrganisationId))
                {
                    return Results.NotFound();
                }

                return Results.Ok(ToApiModel(view));
            });
        });

        api.MapGet("/projects/{projectId:guid}/tasks", async (
            Guid projectId,
            HttpContext context,
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.TaskRead))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            return await ExecuteSafely(async () =>
            {
                var view = await mediator.Send(new GetProjectBoardQuery(accountId, projectId), context.RequestAborted);
                if (!TokenAllowsOrganisation(context, view.OrganisationId))
                {
                    return Results.NotFound();
                }

                return Results.Ok(view.Board.Tasks.Select(ToApiModel));
            });
        });

        api.MapGet("/me/tasks", async (HttpContext context, IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.TaskRead))
            {
                return Results.Forbid();
            }

            var tasks = await mediator.Send(new GetMyTasksQuery(accountId), context.RequestAborted);
            return Results.Ok(tasks.Where(task => TokenAllowsOrganisation(context, task.OrganisationId)));
        });

        api.MapPost("/projects/{projectId:guid}/tasks", async (
            Guid projectId,
            CreateTaskRequest request,
            HttpContext context,
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.TaskWrite))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (!await TokenAllowsProjectAsync(context, projectId, mediator))
            {
                return Results.NotFound();
            }

            return await ExecuteSafely(async () =>
            {
                var task = await mediator.Send(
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
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.TaskWrite))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (!await TokenAllowsProjectAsync(context, projectId, mediator))
            {
                return Results.NotFound();
            }

            return await ExecuteSafely(async () =>
            {
                await mediator.Send(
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
            IMediator mediator) =>
        {
            if (GetAccountId(context) is not { } accountId)
            {
                return Results.Unauthorized();
            }

            if (!HasPermission(context, IntegrationTokenPermissions.TaskWrite))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (!await TokenAllowsProjectAsync(context, projectId, mediator))
            {
                return Results.NotFound();
            }

            return await ExecuteSafely(async () =>
            {
                await mediator.Send(
                    new AssignTaskCommand(accountId, projectId, taskId, request.AssigneeAccountId),
                    context.RequestAborted);
                return Results.NoContent();
            });
        });

        MapIntegrationTokenEndpoints(endpoints);
        return endpoints;
    }

}
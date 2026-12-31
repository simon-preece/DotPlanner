using DotPlanner.Application;
using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Application.Commands;
using DotPlanner.Application.Integrations;
using DotPlanner.Application.Queries;
using DotPlanner.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace DotPlanner.Web.DependencyInjection;

public static class ApplicationServiceRegistration
{
    public static IServiceCollection AddDotPlannerApplication(this IServiceCollection services)
    {
        services.AddScoped<IMediator, Mediator>();
        services.AddScoped<ProjectAccessResolver>();

        AddHandler<GetMyOrganisationsQuery, IReadOnlyList<Organisation>, GetMyOrganisationsHandler>(services);
        AddHandler<GetOrganisationOverviewQuery, OrganisationOverview, GetOrganisationOverviewHandler>(services);
        AddHandler<GetWorkspaceOverviewQuery, WorkspaceOverview, GetWorkspaceOverviewHandler>(services);
        AddHandler<GetProjectBoardQuery, ProjectBoardView, GetProjectBoardHandler>(services);
        AddHandler<GetMyTasksQuery, IReadOnlyList<TaskSummary>, GetMyTasksHandler>(services);
        AddHandler<ListIntegrationTokensQuery, IReadOnlyList<IntegrationTokenSummary>, ListIntegrationTokensHandler>(services);
        AddHandler<CreateOrganisationCommand, Organisation, CreateOrganisationHandler>(services);
        AddHandler<CreateWorkspaceCommand, Workspace, CreateWorkspaceHandler>(services);
        AddHandler<CreateProjectCommand, Project, CreateProjectHandler>(services);
        AddHandler<AddOrganisationMemberCommand, Unit, AddOrganisationMemberHandler>(services);
        AddHandler<AddWorkspaceMemberCommand, Unit, AddWorkspaceMemberHandler>(services);
        AddHandler<RemoveWorkspaceMemberCommand, bool, RemoveWorkspaceMemberHandler>(services);
        AddHandler<SetProjectAccessCommand, Unit, SetProjectAccessHandler>(services);
        AddHandler<CreateTaskCommand, TaskItem, CreateTaskHandler>(services);
        AddHandler<MoveTaskCommand, Unit, MoveTaskHandler>(services);
        AddHandler<AssignTaskCommand, Unit, AssignTaskHandler>(services);
        AddHandler<IssueIntegrationTokenCommand, IssuedIntegrationToken, IssueIntegrationTokenHandler>(services);
        AddHandler<RevokeIntegrationTokenCommand, bool, RevokeIntegrationTokenHandler>(services);

        return services;
    }

    private static void AddHandler<TRequest, TResponse, THandler>(IServiceCollection services)
        where TRequest : IRequest<TResponse>
        where THandler : class, IRequestHandler<TRequest, TResponse>
    {
        services.AddScoped<IRequestHandler<TRequest, TResponse>, THandler>();
        services.AddScoped<IRequestHandlerInvoker, RequestHandlerInvoker<TRequest, TResponse>>();
    }
}
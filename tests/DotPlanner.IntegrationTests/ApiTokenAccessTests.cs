using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Application.Commands;
using DotPlanner.Application.Integrations;
using DotPlanner.Application.Queries;
using DotPlanner.Domain.Entities;
using DotPlanner.Domain.Enums;
using DotPlanner.Infrastructure.Authentication;
using DotPlanner.Web.Endpoints;
using DotPlanner.Web.DependencyInjection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DotPlanner.IntegrationTests;

public sealed class ApiTokenAccessTests
{
    [Fact]
    public async Task ApplicationRequestHandlersAreRegisteredExactlyOnce()
    {
        var fixture = await CreateFixtureAsync();
        await using var app = fixture.App;
        using var scope = app.Services.CreateScope();
        var invokers = scope.ServiceProvider.GetRequiredService<IEnumerable<IRequestHandlerInvoker>>().ToArray();

        Assert.Equal(18, invokers.Length);
        Assert.Equal(invokers.Length, invokers.Select(invoker => invoker.RequestType).Distinct().Count());
    }

    [Fact]
    public async Task ValidOrganisationTokenFiltersMyTasksByProjectVisibilityAndOrganisation()
    {
        var fixture = await CreateFixtureAsync();
        await using var app = fixture.App;
        using var client = fixture.Client;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "dpt_read_organisation_one");

        var response = await client.GetAsync("/api/v1/me/tasks");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var tasks = payload.RootElement.EnumerateArray().ToArray();
        var task = Assert.Single(tasks);
        Assert.Equal(fixture.VisibleTaskId, task.GetProperty("taskId").GetGuid());
        Assert.Equal(fixture.OrganisationOneId, task.GetProperty("organisationId").GetGuid());
    }

    [Fact]
    public async Task InvalidAndRevokedTokensAreRejected()
    {
        var fixture = await CreateFixtureAsync();
        await using var app = fixture.App;
        using var client = fixture.Client;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "dpt_invalid");
        var invalidResponse = await client.GetAsync("/api/v1/me/tasks");
        Assert.Equal(HttpStatusCode.Unauthorized, invalidResponse.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "dpt_revoked_organisation_one");
        var revokedResponse = await client.GetAsync("/api/v1/me/tasks");
        Assert.Equal(HttpStatusCode.Unauthorized, revokedResponse.StatusCode);
    }

    [Fact]
    public async Task OrganisationTokenScopesOrganisationAndWorkspaceReads()
    {
        var fixture = await CreateFixtureAsync();
        await using var app = fixture.App;
        using var client = fixture.Client;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "dpt_read_organisation_one");

        var organisationsResponse = await client.GetAsync("/api/v1/organisations");
        var ownWorkspaceResponse = await client.GetAsync($"/api/v1/workspaces/{fixture.OrganisationOneWorkspaceId}");
        var crossOrganisationWorkspaceResponse = await client.GetAsync($"/api/v1/workspaces/{fixture.OrganisationTwoWorkspaceId}");

        Assert.Equal(HttpStatusCode.OK, organisationsResponse.StatusCode);
        using var payload = JsonDocument.Parse(await organisationsResponse.Content.ReadAsStringAsync());
        var organisation = Assert.Single(payload.RootElement.EnumerateArray());
        Assert.Equal(fixture.OrganisationOneId, organisation.GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.OK, ownWorkspaceResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossOrganisationWorkspaceResponse.StatusCode);
    }

    [Fact]
    public async Task TokenCannotReadOrWriteAnotherOrganisationsProjectOrExceedItsPermissions()
    {
        var fixture = await CreateFixtureAsync();
        await using var app = fixture.App;
        using var client = fixture.Client;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "dpt_read_organisation_one");

        var crossOrganisationRead = await client.GetAsync($"/api/v1/projects/{fixture.OrganisationTwoProjectId}/tasks");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "dpt_project_only_organisation_one");
        var deniedBoardRead = await client.GetAsync($"/api/v1/projects/{fixture.OrganisationOneProjectId}/board");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "dpt_read_organisation_one");
        var deniedWrite = await client.PostAsJsonAsync(
            $"/api/v1/projects/{fixture.OrganisationOneProjectId}/tasks",
            new CreateTaskRequest("Not permitted"));

        Assert.Equal(HttpStatusCode.NotFound, crossOrganisationRead.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deniedBoardRead.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deniedWrite.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "dpt_write_organisation_one");
        var created = await client.PostAsJsonAsync(
            $"/api/v1/projects/{fixture.OrganisationOneProjectId}/tasks",
            new CreateTaskRequest("Created by integration"));
        var crossOrganisationWrite = await client.PostAsJsonAsync(
            $"/api/v1/projects/{fixture.OrganisationTwoProjectId}/tasks",
            new CreateTaskRequest("Must not be created"));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossOrganisationWrite.StatusCode);
    }

    private static async Task<ApiFixture> CreateFixtureAsync()
    {
        var accountId = Guid.NewGuid();
        var otherAccountId = Guid.NewGuid();
        var organisationOne = new Organisation(Guid.NewGuid(), "Organisation one");
        organisationOne.AddMember(accountId, OrganisationRole.Administrator);
        var organisationTwo = new Organisation(Guid.NewGuid(), "Organisation two");
        organisationTwo.AddMember(accountId, OrganisationRole.Member);

        var workspaceOne = new Workspace(Guid.NewGuid(), organisationOne.Id, "Workspace one");
        workspaceOne.AddMember(accountId);
        var workspaceTwo = new Workspace(Guid.NewGuid(), organisationTwo.Id, "Workspace two");
        workspaceTwo.AddMember(accountId);

        var projectOne = new Project(Guid.NewGuid(), workspaceOne.Id, "Visible project");
        var restrictedProject = new Project(Guid.NewGuid(), workspaceOne.Id, "Restricted project");
        restrictedProject.RestrictAccessTo([otherAccountId]);
        var projectTwo = new Project(Guid.NewGuid(), workspaceTwo.Id, "Other organisation project");
        var visibleTaskId = Guid.NewGuid();
        projectOne.Board.CreateTask(visibleTaskId, "Visible task", assigneeAccountId: accountId);
        restrictedProject.Board.CreateTask(Guid.NewGuid(), "Hidden task", assigneeAccountId: accountId);
        projectTwo.Board.CreateTask(Guid.NewGuid(), "Other organisation task", assigneeAccountId: accountId);

        var organisationRepository = new FakeOrganisationRepository([organisationOne, organisationTwo]);
        var workspaceRepository = new FakeWorkspaceRepository([workspaceOne, workspaceTwo]);
        var projectRepository = new FakeProjectRepository([projectOne, restrictedProject, projectTwo]);
        var tokenService = new FakeIntegrationTokenService();
        tokenService.Add("dpt_read_organisation_one", new ValidatedIntegrationToken(
            Guid.NewGuid(), organisationOne.Id, accountId, "Read token",
            IntegrationTokenPermissions.OrganisationRead |
            IntegrationTokenPermissions.WorkspaceRead |
            IntegrationTokenPermissions.TaskRead));
        tokenService.Add("dpt_write_organisation_one", new ValidatedIntegrationToken(
            Guid.NewGuid(), organisationOne.Id, accountId, "Write token", IntegrationTokenPermissions.TaskWrite));
        tokenService.Add("dpt_project_only_organisation_one", new ValidatedIntegrationToken(
            Guid.NewGuid(), organisationOne.Id, accountId, "Project-only token", IntegrationTokenPermissions.ProjectRead));
        tokenService.Add("dpt_revoked_organisation_one", new ValidatedIntegrationToken(
            Guid.NewGuid(), organisationOne.Id, accountId, "Revoked token", IntegrationTokenPermissions.TaskRead));
        tokenService.RevokeSecret("dpt_revoked_organisation_one");

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<IOrganisationRepository>(organisationRepository);
        builder.Services.AddSingleton<IWorkspaceRepository>(workspaceRepository);
        builder.Services.AddSingleton<IProjectRepository>(projectRepository);
        builder.Services.AddSingleton<IAccountDirectory, FakeAccountDirectory>();
        builder.Services.AddSingleton<IIntegrationTokenService>(tokenService);
        builder.Services.AddDotPlannerApplication();
        builder.Services.AddAuthentication(options =>
            {
                options.DefaultScheme = IdentityConstants.ApplicationScheme;
            })
            .AddCookie(IdentityConstants.ApplicationScheme)
            .AddScheme<AuthenticationSchemeOptions, IntegrationTokenAuthenticationHandler>(
                IntegrationTokenDefaults.Scheme,
                _ => { });
        builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy("ApiAccess", policy =>
            {
                policy.AddAuthenticationSchemes(IdentityConstants.ApplicationScheme, IntegrationTokenDefaults.Scheme);
                policy.RequireAuthenticatedUser();
            });
            options.AddPolicy("LocalAccount", policy =>
            {
                policy.AddAuthenticationSchemes(IdentityConstants.ApplicationScheme);
                policy.RequireAuthenticatedUser();
            });
        });

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapDotPlannerApi();
        await app.StartAsync();
        return new ApiFixture(
            app,
            app.GetTestClient(),
            organisationOne.Id,
            workspaceOne.Id,
            workspaceTwo.Id,
            projectOne.Id,
            projectTwo.Id,
            visibleTaskId);
    }

    private sealed record ApiFixture(
        WebApplication App,
        HttpClient Client,
        Guid OrganisationOneId,
        Guid OrganisationOneWorkspaceId,
        Guid OrganisationTwoWorkspaceId,
        Guid OrganisationOneProjectId,
        Guid OrganisationTwoProjectId,
        Guid VisibleTaskId);

    private sealed class FakeOrganisationRepository(IReadOnlyList<Organisation> items) : IOrganisationRepository
    {
        public Task<Organisation?> GetByIdAsync(Guid organisationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.SingleOrDefault(organisation => organisation.Id == organisationId));

        public Task<IReadOnlyList<Organisation>> ListForMemberAsync(Guid accountId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Organisation>>(items.Where(organisation => organisation.IsMember(accountId)).ToArray());

        public Task SaveAsync(Organisation organisation, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeAccountDirectory : IAccountDirectory
    {
        public Task<bool> ExistsAsync(Guid accountId, CancellationToken cancellationToken = default) =>
            Task.FromResult(accountId != Guid.Empty);
    }

    private sealed class FakeWorkspaceRepository(IReadOnlyList<Workspace> items) : IWorkspaceRepository
    {
        public Task<Workspace?> GetByIdAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.SingleOrDefault(workspace => workspace.Id == workspaceId));

        public Task<IReadOnlyList<Workspace>> ListByOrganisationAsync(Guid organisationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Workspace>>(items.Where(workspace => workspace.OrganisationId == organisationId).ToArray());

        public Task SaveAsync(Workspace workspace, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeProjectRepository(IReadOnlyList<Project> items) : IProjectRepository
    {
        public Task<Project?> GetByIdAsync(Guid projectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.SingleOrDefault(project => project.Id == projectId));

        public Task<IReadOnlyList<Project>> ListByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Project>>(items.Where(project => project.WorkspaceId == workspaceId).ToArray());

        public Task SaveAsync(Project project, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeIntegrationTokenService : IIntegrationTokenService
    {
        private readonly Dictionary<string, ValidatedIntegrationToken> _tokens = new(StringComparer.Ordinal);

        public void Add(string secret, ValidatedIntegrationToken token) => _tokens[secret] = token;

        public void RevokeSecret(string secret) => _tokens.Remove(secret);

        public Task<IssuedIntegrationToken> IssueAsync(
            Guid organisationId,
            Guid createdByAccountId,
            string name,
            IntegrationTokenPermissions permissions,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ValidatedIntegrationToken?> ValidateAsync(string secret, CancellationToken cancellationToken = default) =>
            Task.FromResult(_tokens.GetValueOrDefault(secret));

        public Task<IReadOnlyList<IntegrationTokenSummary>> ListForOrganisationAsync(
            Guid organisationId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IntegrationTokenSummary>>([]);

        public Task<bool> RevokeAsync(Guid organisationId, Guid tokenId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }
}
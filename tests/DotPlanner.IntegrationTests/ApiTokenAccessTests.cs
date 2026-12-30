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
    public async Task ValidTeamTokenFiltersMyTasksByProjectVisibilityAndTeam()
    {
        var fixture = await CreateFixtureAsync();
        await using var app = fixture.App;
        using var client = fixture.Client;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "dpt_read_team_one");

        var response = await client.GetAsync("/api/v1/me/tasks");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var tasks = payload.RootElement.EnumerateArray().ToArray();
        var task = Assert.Single(tasks);
        Assert.Equal(fixture.VisibleTaskId, task.GetProperty("taskId").GetGuid());
        Assert.Equal(fixture.TeamOneId, task.GetProperty("teamId").GetGuid());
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

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "dpt_revoked_team_one");
        var revokedResponse = await client.GetAsync("/api/v1/me/tasks");
        Assert.Equal(HttpStatusCode.Unauthorized, revokedResponse.StatusCode);
    }

    [Fact]
    public async Task TokenCannotReadOrWriteAnotherTeamsProjectOrExceedItsPermissions()
    {
        var fixture = await CreateFixtureAsync();
        await using var app = fixture.App;
        using var client = fixture.Client;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "dpt_read_team_one");

        var crossTeamRead = await client.GetAsync($"/api/v1/projects/{fixture.TeamTwoProjectId}/tasks");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "dpt_project_only_team_one");
        var deniedBoardRead = await client.GetAsync($"/api/v1/projects/{fixture.TeamOneProjectId}/board");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "dpt_read_team_one");
        var deniedWrite = await client.PostAsJsonAsync(
            $"/api/v1/projects/{fixture.TeamOneProjectId}/tasks",
            new CreateTaskRequest("Not permitted"));

        Assert.Equal(HttpStatusCode.NotFound, crossTeamRead.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deniedBoardRead.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deniedWrite.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "dpt_write_team_one");
        var created = await client.PostAsJsonAsync(
            $"/api/v1/projects/{fixture.TeamOneProjectId}/tasks",
            new CreateTaskRequest("Created by integration"));
        var crossTeamWrite = await client.PostAsJsonAsync(
            $"/api/v1/projects/{fixture.TeamTwoProjectId}/tasks",
            new CreateTaskRequest("Must not be created"));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossTeamWrite.StatusCode);
    }

    private static async Task<ApiFixture> CreateFixtureAsync()
    {
        var accountId = Guid.NewGuid();
        var otherAccountId = Guid.NewGuid();
        var teamOne = new Team(Guid.NewGuid(), "Team one");
        teamOne.AddMember(accountId, TeamRole.Administrator);
        var teamTwo = new Team(Guid.NewGuid(), "Team two");
        teamTwo.AddMember(accountId, TeamRole.Member);

        var workspaceOne = new Workspace(Guid.NewGuid(), teamOne.Id, "Workspace one");
        workspaceOne.AddMember(accountId);
        var workspaceTwo = new Workspace(Guid.NewGuid(), teamTwo.Id, "Workspace two");
        workspaceTwo.AddMember(accountId);

        var projectOne = new Project(Guid.NewGuid(), workspaceOne.Id, "Visible project");
        var restrictedProject = new Project(Guid.NewGuid(), workspaceOne.Id, "Restricted project");
        restrictedProject.RestrictAccessTo([otherAccountId]);
        var projectTwo = new Project(Guid.NewGuid(), workspaceTwo.Id, "Other team project");
        var visibleTaskId = Guid.NewGuid();
        projectOne.Board.CreateTask(visibleTaskId, "Visible task", assigneeAccountId: accountId);
        restrictedProject.Board.CreateTask(Guid.NewGuid(), "Hidden task", assigneeAccountId: accountId);
        projectTwo.Board.CreateTask(Guid.NewGuid(), "Other team task", assigneeAccountId: accountId);

        var teamRepository = new FakeTeamRepository([teamOne, teamTwo]);
        var workspaceRepository = new FakeWorkspaceRepository([workspaceOne, workspaceTwo]);
        var projectRepository = new FakeProjectRepository([projectOne, restrictedProject, projectTwo]);
        var tokenService = new FakeIntegrationTokenService();
        tokenService.Add("dpt_read_team_one", new ValidatedIntegrationToken(
            Guid.NewGuid(), teamOne.Id, accountId, "Read token", IntegrationTokenPermissions.TaskRead));
        tokenService.Add("dpt_write_team_one", new ValidatedIntegrationToken(
            Guid.NewGuid(), teamOne.Id, accountId, "Write token", IntegrationTokenPermissions.TaskWrite));
        tokenService.Add("dpt_project_only_team_one", new ValidatedIntegrationToken(
            Guid.NewGuid(), teamOne.Id, accountId, "Project-only token", IntegrationTokenPermissions.ProjectRead));
        tokenService.Add("dpt_revoked_team_one", new ValidatedIntegrationToken(
            Guid.NewGuid(), teamOne.Id, accountId, "Revoked token", IntegrationTokenPermissions.TaskRead));
        tokenService.RevokeSecret("dpt_revoked_team_one");

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<ITeamRepository>(teamRepository);
        builder.Services.AddSingleton<IWorkspaceRepository>(workspaceRepository);
        builder.Services.AddSingleton<IProjectRepository>(projectRepository);
        builder.Services.AddSingleton<IAccountDirectory, FakeAccountDirectory>();
        builder.Services.AddSingleton<IIntegrationTokenService>(tokenService);
        builder.Services.AddScoped<ProjectAccessResolver>();
        builder.Services.AddScoped<GetTeamOverviewHandler>();
        builder.Services.AddScoped<GetWorkspaceOverviewHandler>();
        builder.Services.AddScoped<GetProjectBoardHandler>();
        builder.Services.AddScoped<GetMyTasksHandler>();
        builder.Services.AddScoped<CreateTeamHandler>();
        builder.Services.AddScoped<AddTeamMemberHandler>();
        builder.Services.AddScoped<CreateWorkspaceHandler>();
        builder.Services.AddScoped<AddWorkspaceMemberHandler>();
        builder.Services.AddScoped<RemoveWorkspaceMemberHandler>();
        builder.Services.AddScoped<CreateProjectHandler>();
        builder.Services.AddScoped<SetProjectAccessHandler>();
        builder.Services.AddScoped<CreateTaskHandler>();
        builder.Services.AddScoped<MoveTaskHandler>();
        builder.Services.AddScoped<AssignTaskHandler>();
        builder.Services.AddScoped<IssueIntegrationTokenHandler>();
        builder.Services.AddScoped<ListIntegrationTokensHandler>();
        builder.Services.AddScoped<RevokeIntegrationTokenHandler>();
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
        return new ApiFixture(app, app.GetTestClient(), teamOne.Id, projectOne.Id, projectTwo.Id, visibleTaskId);
    }

    private sealed record ApiFixture(
        WebApplication App,
        HttpClient Client,
        Guid TeamOneId,
        Guid TeamOneProjectId,
        Guid TeamTwoProjectId,
        Guid VisibleTaskId);

    private sealed class FakeTeamRepository(IReadOnlyList<Team> items) : ITeamRepository
    {
        public Task<Team?> GetByIdAsync(Guid teamId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.SingleOrDefault(team => team.Id == teamId));

        public Task<IReadOnlyList<Team>> ListForMemberAsync(Guid accountId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Team>>(items.Where(team => team.IsMember(accountId)).ToArray());

        public Task SaveAsync(Team team, CancellationToken cancellationToken = default) => Task.CompletedTask;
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

        public Task<IReadOnlyList<Workspace>> ListByTeamAsync(Guid teamId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Workspace>>(items.Where(workspace => workspace.TeamId == teamId).ToArray());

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
            Guid teamId,
            Guid createdByAccountId,
            string name,
            IntegrationTokenPermissions permissions,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ValidatedIntegrationToken?> ValidateAsync(string secret, CancellationToken cancellationToken = default) =>
            Task.FromResult(_tokens.GetValueOrDefault(secret));

        public Task<IReadOnlyList<IntegrationTokenSummary>> ListForTeamAsync(
            Guid teamId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IntegrationTokenSummary>>([]);

        public Task<bool> RevokeAsync(Guid teamId, Guid tokenId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }
}
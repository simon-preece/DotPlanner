using DotPlanner.Application.Authorization;
using DotPlanner.Application.Commands;
using DotPlanner.Application.Queries;
using DotPlanner.Infrastructure;
using DotPlanner.Infrastructure.Authentication;
using DotPlanner.Infrastructure.Identity;
using DotPlanner.Infrastructure.Persistence;
using DotPlanner.Web.Components;
using DotPlanner.Web.Endpoints;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddDotPlannerInfrastructure(builder.Configuration);
builder.Services.AddScoped<ProjectAccessResolver>();
builder.Services.AddScoped<GetMyOrganisationsHandler>();
builder.Services.AddScoped<GetOrganisationOverviewHandler>();
builder.Services.AddScoped<GetWorkspaceOverviewHandler>();
builder.Services.AddScoped<GetProjectBoardHandler>();
builder.Services.AddScoped<GetMyTasksHandler>();
builder.Services.AddScoped<CreateOrganisationHandler>();
builder.Services.AddScoped<AddOrganisationMemberHandler>();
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
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var authentication = builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = IdentityConstants.ApplicationScheme;
    options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
    options.DefaultSignInScheme = IdentityConstants.ApplicationScheme;
});
authentication.AddIdentityCookies();
authentication.AddScheme<AuthenticationSchemeOptions, IntegrationTokenAuthenticationHandler>(
    IntegrationTokenDefaults.Scheme,
    _ => { });

var oidcAuthority = builder.Configuration["Authentication:OpenIdConnect:Authority"];
if (!string.IsNullOrWhiteSpace(oidcAuthority))
{
    var oidcClientId = builder.Configuration["Authentication:OpenIdConnect:ClientId"];
    var oidcClientSecret = builder.Configuration["Authentication:OpenIdConnect:ClientSecret"];
    if (string.IsNullOrWhiteSpace(oidcClientId) || string.IsNullOrWhiteSpace(oidcClientSecret))
    {
        throw new InvalidOperationException(
            "OpenID Connect is enabled but Authentication:OpenIdConnect:ClientId or ClientSecret is missing.");
    }

    authentication.AddOpenIdConnect("oidc", options =>
    {
        options.Authority = oidcAuthority;
        options.ClientId = oidcClientId;
        options.ClientSecret = oidcClientSecret;
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.SignInScheme = IdentityConstants.ExternalScheme;
        options.SaveTokens = true;
        options.Scope.Add("email");
        options.Scope.Add("profile");
    });
}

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
builder.Services.AddCascadingAuthenticationState();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var database = scope.ServiceProvider.GetRequiredService<DotPlannerDbContext>();
    await database.Database.MigrateAsync();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapAccountEndpoints();
app.MapDotPlannerApi();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public partial class Program;
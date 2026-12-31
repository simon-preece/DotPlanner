using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DotPlanner.Infrastructure.Identity;
using DotPlanner.Infrastructure.Persistence;
using DotPlanner.Web.Endpoints;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DotPlanner.IntegrationTests;

public sealed class AccountEndpointTests
{
    [Fact]
    public async Task LocalAccountCanRegisterAndSignInWithAntiforgeryProtection()
    {
        var app = await CreateAccountHostAsync();
        await using var disposableApp = app;
        using var client = app.GetTestClient();
        var requestToken = await GetRequestTokenAsync(client);

        var registration = await PostFormAsync(client, "/account/register", requestToken, new Dictionary<string, string>
        {
            ["Email"] = "person@example.test",
            ["DisplayName"] = "Test Person",
            ["Password"] = "A-Secure-Password123!",
            ["ReturnUrl"] = "/organisations"
        });
        using (var scope = app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var registeredUser = await users.FindByEmailAsync("person@example.test");
            Assert.NotNull(registeredUser);
            Assert.True(await users.CheckPasswordAsync(registeredUser, "A-Secure-Password123!"));
        }
        var login = await PostFormAsync(client, "/account/login", requestToken, new Dictionary<string, string>
        {
            ["Email"] = "person@example.test",
            ["Password"] = "A-Secure-Password123!",
            ["ReturnUrl"] = "/organisations"
        });

        Assert.Equal(HttpStatusCode.Redirect, registration.StatusCode);
        Assert.Equal("/organisations", registration.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal("/organisations", login.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task ExternalSignInIsUnavailableWhenOpenIdConnectIsNotConfigured()
    {
        var app = await CreateAccountHostAsync();
        await using var disposableApp = app;
        using var client = app.GetTestClient();

        var response = await client.GetAsync("/account/external-login");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static async Task<WebApplication> CreateAccountHostAsync()
    {
        var builder = WebApplication.CreateBuilder();
        var databaseName = Guid.NewGuid().ToString();
        builder.WebHost.UseTestServer();
        builder.Services.AddDbContext<TestIdentityDbContext>(options =>
            options.UseInMemoryDatabase(databaseName));
        builder.Services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<TestIdentityDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();
        var authentication = builder.Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = IdentityConstants.ApplicationScheme;
            options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
            options.DefaultSignInScheme = IdentityConstants.ApplicationScheme;
        });
        authentication.AddIdentityCookies();
        builder.Services.AddAuthorization();
        builder.Services.AddAntiforgery();

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();
        app.MapAccountEndpoints();
        app.MapGet("/test/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            return Results.Json(new { requestToken = tokens.RequestToken });
        });
        await app.StartAsync();
        return app;
    }

    private static async Task<string> GetRequestTokenAsync(HttpClient client)
    {
        var response = await client.GetAsync("/test/antiforgery");
        response.EnsureSuccessStatusCode();
        using var payload = await response.Content.ReadFromJsonAsync<JsonDocument>();
        var cookie = response.Headers.GetValues("Set-Cookie").Single().Split(';', 2)[0];
        client.DefaultRequestHeaders.Add("Cookie", cookie);
        return payload!.RootElement.GetProperty("requestToken").GetString()!;
    }

    private static Task<HttpResponseMessage> PostFormAsync(
        HttpClient client,
        string path,
        string requestToken,
        Dictionary<string, string> values)
    {
        values["__RequestVerificationToken"] = requestToken;
        return client.PostAsync(path, new FormUrlEncodedContent(values));
    }

    private sealed class TestIdentityDbContext(DbContextOptions<TestIdentityDbContext> options)
        : DotPlannerDbContext(options);
}
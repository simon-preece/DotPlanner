using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DotPlanner.Infrastructure.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;

namespace DotPlanner.Web.Endpoints;

public static class AccountEndpointRegistration
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/account/register", async (
            HttpContext context,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            SignInManager<ApplicationUser> signInManager) =>
        {
            if (!await IsAntiforgeryValidAsync(context, antiforgery))
            {
                return Results.BadRequest();
            }

            var form = await context.Request.ReadFormAsync(context.RequestAborted);
            var email = form["Email"].ToString().Trim();
            var displayName = form["DisplayName"].ToString().Trim();
            var password = form["Password"].ToString();
            if (string.IsNullOrWhiteSpace(email) || email.Length > 256 ||
                string.IsNullOrWhiteSpace(displayName) || displayName.Length > 200 ||
                string.IsNullOrEmpty(password))
            {
                return Results.LocalRedirect("/register?error=invalid");
            }

            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = email,
                Email = email,
                DisplayName = displayName
            };
            var createResult = await users.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                return Results.LocalRedirect("/register?error=invalid");
            }

            await signInManager.SignInAsync(user, isPersistent: false);
            return Results.LocalRedirect(SafeReturnUrl(form["ReturnUrl"].ToString()));
        });

        endpoints.MapPost("/account/login", async (
            HttpContext context,
            IAntiforgery antiforgery,
            UserManager<ApplicationUser> users,
            SignInManager<ApplicationUser> signInManager) =>
        {
            if (!await IsAntiforgeryValidAsync(context, antiforgery))
            {
                return Results.BadRequest();
            }

            var form = await context.Request.ReadFormAsync(context.RequestAborted);
            var email = form["Email"].ToString().Trim();
            var password = form["Password"].ToString();
            var user = string.IsNullOrWhiteSpace(email) ? null : await users.FindByEmailAsync(email);
            if (user is null)
            {
                return Results.LocalRedirect("/login?error=invalid");
            }

            var rememberMe = bool.TryParse(form["RememberMe"], out var remember) && remember;
            var result = await signInManager.PasswordSignInAsync(user, password, rememberMe, lockoutOnFailure: true);
            return result.Succeeded
                ? Results.LocalRedirect(SafeReturnUrl(form["ReturnUrl"].ToString()))
                : Results.LocalRedirect("/login?error=invalid");
        });

        endpoints.MapPost("/account/logout", async (HttpContext context, IAntiforgery antiforgery) =>
        {
            if (!await IsAntiforgeryValidAsync(context, antiforgery))
            {
                return Results.BadRequest();
            }

            await context.SignOutAsync(IdentityConstants.ApplicationScheme);
            return Results.LocalRedirect("/");
        });

        endpoints.MapGet("/account/external-login", (
            HttpContext context,
            string? returnUrl,
            IConfiguration configuration,
            SignInManager<ApplicationUser> signInManager) =>
        {
            if (context.User.Identity?.IsAuthenticated == true)
            {
                return Results.LocalRedirect("/organisations");
            }

            if (string.IsNullOrWhiteSpace(configuration["Authentication:OpenIdConnect:Authority"]))
            {
                return Results.NotFound();
            }

            var callback = $"/account/external-callback?returnUrl={Uri.EscapeDataString(SafeReturnUrl(returnUrl))}";
            var properties = signInManager.ConfigureExternalAuthenticationProperties("oidc", callback);
            return Results.Challenge(properties, ["oidc"]);
        });

        endpoints.MapPost("/account/link-external", async (
            HttpContext context,
            IAntiforgery antiforgery,
            IConfiguration configuration,
            SignInManager<ApplicationUser> signInManager) =>
        {
            if (context.User.Identity?.IsAuthenticated != true)
            {
                return Results.Unauthorized();
            }

            if (!await IsAntiforgeryValidAsync(context, antiforgery))
            {
                return Results.BadRequest();
            }

            if (string.IsNullOrWhiteSpace(configuration["Authentication:OpenIdConnect:Authority"]))
            {
                return Results.NotFound();
            }

            var form = await context.Request.ReadFormAsync(context.RequestAborted);
            var callback = $"/account/external-callback?returnUrl={Uri.EscapeDataString(SafeReturnUrl(form["ReturnUrl"].ToString()))}";
            var properties = signInManager.ConfigureExternalAuthenticationProperties("oidc", callback);
            return Results.Challenge(properties, ["oidc"]);
        });

        endpoints.MapGet("/account/external-callback", async (
            HttpContext context,
            string? returnUrl,
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> users) =>
        {
            var info = await signInManager.GetExternalLoginInfoAsync();
            if (info is null)
            {
                return Results.LocalRedirect("/login?error=external");
            }

            var externalUser = await users.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
            var currentUser = await users.GetUserAsync(context.User);
            ApplicationUser user;
            if (currentUser is not null)
            {
                if (externalUser is not null && externalUser.Id != currentUser.Id)
                {
                    return Results.LocalRedirect("/login?error=account-linked");
                }

                if (externalUser is null)
                {
                    var addLoginResult = await users.AddLoginAsync(currentUser, info);
                    if (!addLoginResult.Succeeded)
                    {
                        return Results.LocalRedirect("/login?error=external");
                    }
                }

                user = currentUser;
            }
            else if (externalUser is not null)
            {
                user = externalUser;
            }
            else
            {
                var email = info.Principal.FindFirstValue(ClaimTypes.Email) ?? info.Principal.FindFirstValue("email");
                if (email is { Length: > 256 })
                {
                    return Results.LocalRedirect("/login?error=external");
                }
                if (!string.IsNullOrWhiteSpace(email) && await users.FindByEmailAsync(email) is not null)
                {
                    return Results.LocalRedirect("/login?error=account-exists");
                }

                var providerIdentity = $"{info.LoginProvider}:{info.ProviderKey}";
                var userName = "oidc_" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(providerIdentity)))
                    .ToLowerInvariant();
                var displayName = info.Principal.FindFirstValue("name") ?? email ?? userName;
                if (displayName.Length > 200)
                {
                    displayName = displayName[..200];
                }

                user = new ApplicationUser
                {
                    Id = Guid.NewGuid(),
                    UserName = userName,
                    Email = string.IsNullOrWhiteSpace(email) ? null : email,
                    DisplayName = displayName,
                    EmailConfirmed = string.Equals(
                        info.Principal.FindFirstValue("email_verified"),
                        "true",
                        StringComparison.OrdinalIgnoreCase)
                };

                var createResult = await users.CreateAsync(user);
                if (!createResult.Succeeded)
                {
                    return Results.LocalRedirect("/login?error=external");
                }

                var addLoginResult = await users.AddLoginAsync(user, info);
                if (!addLoginResult.Succeeded)
                {
                    await users.DeleteAsync(user);
                    return Results.LocalRedirect("/login?error=external");
                }
            }

            await signInManager.SignInAsync(user, isPersistent: false, info.LoginProvider);
            await signInManager.UpdateExternalAuthenticationTokensAsync(info);
            return Results.LocalRedirect(SafeReturnUrl(returnUrl));
        });

        return endpoints;
    }

    private static async Task<bool> IsAntiforgeryValidAsync(HttpContext context, IAntiforgery antiforgery)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(context);
            return true;
        }
        catch (AntiforgeryValidationException)
        {
            return false;
        }
    }

    private static string SafeReturnUrl(string? returnUrl) =>
        !string.IsNullOrWhiteSpace(returnUrl) &&
        returnUrl.StartsWith("/", StringComparison.Ordinal) &&
        !returnUrl.StartsWith("//", StringComparison.Ordinal) &&
        !returnUrl.StartsWith("/\\", StringComparison.Ordinal)
            ? returnUrl
            : "/organisations";
}
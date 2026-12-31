using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Integrations;
using DotPlanner.Infrastructure.Identity;
using DotPlanner.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DotPlanner.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddDotPlannerInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var provider = configuration["Database:Provider"]?.Trim();
        var normalizedProvider = string.IsNullOrWhiteSpace(provider) ? "postgresql" : provider.ToLowerInvariant();

        if (normalizedProvider is not ("postgresql" or "postgres" or "sqlserver" or "mssql"))
        {
            throw new InvalidOperationException(
                $"Unsupported database provider '{provider}'. Supported values are 'PostgreSQL' and 'SqlServer'.");
        }

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Database connection is missing. Set ConnectionStrings:DefaultConnection (or ConnectionStrings__DefaultConnection).");
        }

        var migrationsAssembly = typeof(DependencyInjection).Assembly.GetName().Name!;
        switch (normalizedProvider)
        {
            case "postgresql":
            case "postgres":
                services.AddDbContext<PostgreSqlDotPlannerDbContext>(options =>
                    options.UseNpgsql(connectionString, postgres => postgres.MigrationsAssembly(migrationsAssembly)));
                services.AddScoped<DotPlannerDbContext>(providerServices =>
                    providerServices.GetRequiredService<PostgreSqlDotPlannerDbContext>());
                break;
            case "sqlserver":
            case "mssql":
                services.AddDbContext<SqlServerDotPlannerDbContext>(options =>
                    options.UseSqlServer(connectionString, sqlServer => sqlServer.MigrationsAssembly(migrationsAssembly)));
                services.AddScoped<DotPlannerDbContext>(providerServices =>
                    providerServices.GetRequiredService<SqlServerDotPlannerDbContext>());
                break;
            default:
                throw new InvalidOperationException("The configured database provider was not recognized.");
        }

        services.AddScoped<IOrganisationRepository, EfOrganisationRepository>();
        services.AddScoped<IWorkspaceRepository, EfWorkspaceRepository>();
        services.AddScoped<IProjectRepository, EfProjectRepository>();
        services.AddScoped<IAccountDirectory, EfAccountDirectory>();
        services.AddScoped<IIntegrationTokenService, EfIntegrationTokenService>();

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<DotPlannerDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        return services;
    }
}
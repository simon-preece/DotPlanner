using DotPlanner.Infrastructure;
using DotPlanner.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DotPlanner.Infrastructure.Tests;

public sealed class DatabaseProviderTests
{
    [Theory]
    [InlineData("PostgreSQL", "Npgsql.EntityFrameworkCore.PostgreSQL")]
    [InlineData("SqlServer", "Microsoft.EntityFrameworkCore.SqlServer")]
    public void ConfiguredProviderBuildsTheExpectedContext(string provider, string expectedProviderName)
    {
        var configuration = CreateConfiguration(provider, "Server=localhost;Database=dotplanner;User Id=sa;Password=DotPlanner-Test1!");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDotPlannerInfrastructure(configuration);
        using var serviceProvider = services.BuildServiceProvider();

        var context = serviceProvider.GetRequiredService<DotPlannerDbContext>();

        Assert.Equal(expectedProviderName, context.Database.ProviderName);
    }

    [Fact]
    public void MissingProviderDefaultsToPostgreSql()
    {
        var configuration = CreateConfiguration(null, "Host=localhost;Database=dotplanner");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDotPlannerInfrastructure(configuration);
        using var serviceProvider = services.BuildServiceProvider();

        var context = serviceProvider.GetRequiredService<DotPlannerDbContext>();

        Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", context.Database.ProviderName);
    }

    [Fact]
    public void UnsupportedProviderProducesAnActionableConfigurationError()
    {
        var configuration = CreateConfiguration("SQLite", "Data Source=dotplanner.db");
        var services = new ServiceCollection();

        var error = Assert.Throws<InvalidOperationException>(
            () => services.AddDotPlannerInfrastructure(configuration));

        Assert.Contains("PostgreSQL", error.Message);
        Assert.Contains("SqlServer", error.Message);
    }

    [Fact]
    public void MissingConnectionStringProducesAnActionableConfigurationError()
    {
        var configuration = CreateConfiguration("PostgreSQL", null);
        var services = new ServiceCollection();

        var error = Assert.Throws<InvalidOperationException>(
            () => services.AddDotPlannerInfrastructure(configuration));

        Assert.Contains("ConnectionStrings:DefaultConnection", error.Message);
    }

    private static IConfiguration CreateConfiguration(string? provider, string? connectionString) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = provider,
                ["ConnectionStrings:DefaultConnection"] = connectionString
            })
            .Build();
}
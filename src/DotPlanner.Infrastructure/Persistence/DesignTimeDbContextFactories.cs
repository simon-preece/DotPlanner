using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DotPlanner.Infrastructure.Persistence;

public sealed class PostgreSqlDesignTimeDbContextFactory : IDesignTimeDbContextFactory<PostgreSqlDotPlannerDbContext>
{
    public PostgreSqlDotPlannerDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlDotPlannerDbContext>()
            .UseNpgsql("Host=localhost;Database=dotplanner;Username=dotplanner;Password=dotplanner")
            .Options;
        return new PostgreSqlDotPlannerDbContext(options);
    }
}

public sealed class SqlServerDesignTimeDbContextFactory : IDesignTimeDbContextFactory<SqlServerDotPlannerDbContext>
{
    public SqlServerDotPlannerDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SqlServerDotPlannerDbContext>()
            .UseSqlServer("Server=localhost;Database=dotplanner;User Id=sa;Password=DotPlanner-Test1!;TrustServerCertificate=True")
            .Options;
        return new SqlServerDotPlannerDbContext(options);
    }
}
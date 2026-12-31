using DotPlanner.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DotPlanner.Infrastructure.Persistence;

public abstract class DotPlannerDbContext(DbContextOptions options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<OrganisationRecord> Organisations => Set<OrganisationRecord>();

    public DbSet<WorkspaceRecord> Workspaces => Set<WorkspaceRecord>();

    public DbSet<ProjectRecord> Projects => Set<ProjectRecord>();

    public DbSet<IntegrationTokenRecord> IntegrationTokens => Set<IntegrationTokenRecord>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<OrganisationRecord>(entity =>
        {
            entity.ToTable("Organisations");
            entity.HasKey(organisation => organisation.Id);
            entity.Property(organisation => organisation.Name).HasMaxLength(200).IsRequired();
            entity.HasMany(organisation => organisation.Memberships)
                .WithOne()
                .HasForeignKey(membership => membership.OrganisationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(organisation => organisation.Workspaces)
                .WithOne(workspace => workspace.Organisation)
                .HasForeignKey(workspace => workspace.OrganisationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<OrganisationMembershipRecord>(entity =>
        {
            entity.ToTable("OrganisationMemberships");
            entity.HasKey(membership => new { OrganisationId = membership.OrganisationId, membership.AccountId });
            entity.HasIndex(membership => membership.AccountId);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(membership => membership.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WorkspaceRecord>(entity =>
        {
            entity.ToTable("Workspaces");
            entity.HasKey(workspace => workspace.Id);
            entity.Property(workspace => workspace.Name).HasMaxLength(200).IsRequired();
            entity.HasIndex(workspace => workspace.OrganisationId);
            entity.HasMany(workspace => workspace.Memberships)
                .WithOne()
                .HasForeignKey(membership => membership.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(workspace => workspace.Projects)
                .WithOne(project => project.Workspace)
                .HasForeignKey(project => project.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WorkspaceMembershipRecord>(entity =>
        {
            entity.ToTable("WorkspaceMemberships");
            entity.HasKey(membership => new { membership.WorkspaceId, membership.AccountId });
            entity.HasIndex(membership => membership.AccountId);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(membership => membership.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ProjectRecord>(entity =>
        {
            entity.ToTable("Projects");
            entity.HasKey(project => project.Id);
            entity.Property(project => project.Name).HasMaxLength(200).IsRequired();
            entity.HasIndex(project => project.WorkspaceId);
            entity.HasMany(project => project.Restrictions)
                .WithOne()
                .HasForeignKey(restriction => restriction.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(project => project.Tasks)
                .WithOne()
                .HasForeignKey(task => task.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ProjectRestrictionRecord>(entity =>
        {
            entity.ToTable("ProjectRestrictions");
            entity.HasKey(restriction => new { restriction.ProjectId, restriction.AccountId });
            entity.HasIndex(restriction => restriction.AccountId);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(restriction => restriction.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TaskRecord>(entity =>
        {
            entity.ToTable("Tasks");
            entity.HasKey(task => task.Id);
            entity.Property(task => task.Title).HasMaxLength(200).IsRequired();
            entity.Property(task => task.Description).HasMaxLength(10000).IsRequired();
            entity.HasIndex(task => new { task.ProjectId, task.AssigneeAccountId });
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(task => task.AssigneeAccountId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<IntegrationTokenRecord>(entity =>
        {
            entity.ToTable("IntegrationTokens");
            entity.HasKey(token => token.Id);
            entity.Property(token => token.Name).HasMaxLength(200).IsRequired();
            entity.Property(token => token.TokenHash).HasMaxLength(64).IsRequired();
            entity.HasIndex(token => token.TokenHash).IsUnique();
            entity.HasIndex(token => token.OrganisationId);
            entity.HasOne<OrganisationRecord>()
                .WithMany()
                .HasForeignKey(token => token.OrganisationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(token => token.CreatedByAccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ApplicationUser>().Property(user => user.DisplayName).HasMaxLength(200).IsRequired();
    }
}

public sealed class PostgreSqlDotPlannerDbContext(DbContextOptions<PostgreSqlDotPlannerDbContext> options)
    : DotPlannerDbContext(options);

public sealed class SqlServerDotPlannerDbContext(DbContextOptions<SqlServerDotPlannerDbContext> options)
    : DotPlannerDbContext(options);
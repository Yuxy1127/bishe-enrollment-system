using BiShe.Domain;
using Microsoft.EntityFrameworkCore;
using DomainApplication = BiShe.Domain.Application;

namespace BiShe.Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<Batch> Batches => Set<Batch>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<TopicTeacher> TopicTeachers => Set<TopicTeacher>();
    public DbSet<DomainApplication> Applications => Set<DomainApplication>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Account).IsUnique();
            entity.Property(x => x.Account).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(60).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(120);
            entity.Property(x => x.Major).HasMaxLength(80);
            entity.Property(x => x.PasswordHash).HasMaxLength(300).IsRequired();
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("Roles");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(60).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(300);
        });

        modelBuilder.Entity<Permission>(entity =>
        {
            entity.ToTable("Permissions");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Group).HasMaxLength(40).IsRequired();
        });

        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.ToTable("UserRoles");
            entity.HasKey(x => new { x.UserId, x.RoleId });
            entity.HasOne(x => x.User).WithMany(x => x.UserRoles).HasForeignKey(x => x.UserId);
            entity.HasOne(x => x.Role).WithMany(x => x.UserRoles).HasForeignKey(x => x.RoleId);
        });

        modelBuilder.Entity<RolePermission>(entity =>
        {
            entity.ToTable("RolePermissions");
            entity.HasKey(x => new { x.RoleId, x.PermissionId });
            entity.HasOne(x => x.Role).WithMany(x => x.RolePermissions).HasForeignKey(x => x.RoleId);
            entity.HasOne(x => x.Permission).WithMany(x => x.RolePermissions).HasForeignKey(x => x.PermissionId);
        });

        modelBuilder.Entity<Batch>(entity =>
        {
            entity.ToTable("Batches");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.AcademicYear).IsUnique();
            entity.Property(x => x.AcademicYear).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
        });

        modelBuilder.Entity<Topic>(entity =>
        {
            entity.ToTable("Topics");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.Requirements).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.Major).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            entity.HasIndex(x => new { x.BatchId, x.Status });
            entity.HasOne(x => x.Batch).WithMany(x => x.Topics).HasForeignKey(x => x.BatchId);
        });

        modelBuilder.Entity<TopicTeacher>(entity =>
        {
            entity.ToTable("TopicTeachers");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TopicId, x.TeacherId }).IsUnique();
            entity.Property(x => x.AssignmentRole).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.InvitationStatus).HasConversion<string>().HasMaxLength(20);
            entity.HasOne(x => x.Topic).WithMany(x => x.Teachers).HasForeignKey(x => x.TopicId);
            entity.HasOne(x => x.Teacher).WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DomainApplication>(entity =>
        {
            entity.ToTable("Applications");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TopicId, x.StudentId }).IsUnique();
            entity.Property(x => x.Statement).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.ReviewComment).HasMaxLength(500);
            entity.Property(x => x.StatusReason).HasMaxLength(300);
            entity.Property(x => x.ExitReason).HasMaxLength(500);
            entity.HasOne(x => x.Topic).WithMany(x => x.Applications).HasForeignKey(x => x.TopicId);
            entity.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Reviewer).WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.ExitOperator).WithMany().HasForeignKey(x => x.ExitedBy).OnDelete(DeleteBehavior.Restrict);

            var filteredIndex = Database.ProviderName?.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) == true
                ? "[Status] = 'Approved'"
                : "\"Status\" = 'Approved'";
            entity.HasIndex(x => x.StudentId)
                .IsUnique()
                .HasFilter(filteredIndex)
                .HasDatabaseName("UX_Applications_OneApprovedPerStudent");
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Action).HasMaxLength(80).IsRequired();
            entity.Property(x => x.EntityType).HasMaxLength(60).IsRequired();
            entity.Property(x => x.EntityId).HasMaxLength(80);
            entity.Property(x => x.Detail).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.IpAddress).HasMaxLength(80);
            entity.HasIndex(x => x.CreatedAt);
            entity.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
        });
    }
}

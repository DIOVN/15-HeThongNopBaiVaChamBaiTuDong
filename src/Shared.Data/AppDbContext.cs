using Microsoft.EntityFrameworkCore;
using Shared.Contracts.Entities;
using Shared.Contracts.Enums;

namespace Shared.Data;

/// <summary>
/// DbContext dùng chung giữa Submission.Api và Grading.Worker để truy cập PostgreSQL.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<Submission> Submissions => Set<Submission>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Student>(entity =>
        {
            entity.ToTable("students");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.StudentCode).HasMaxLength(32).IsRequired();
            entity.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(200).IsRequired();
            entity.Property(x => x.CreatedAt).IsRequired();

            entity.HasIndex(x => x.StudentCode).IsUnique();
            entity.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<Assignment>(entity =>
        {
            entity.ToTable("assignments");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.MaxScore).HasPrecision(5, 2).IsRequired();
            entity.Property(x => x.GradingRule).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.CreatedAt).IsRequired();
        });

        modelBuilder.Entity<Submission>(entity =>
        {
            entity.ToTable("submissions");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Content).HasMaxLength(20000).IsRequired();
            entity.Property(x => x.SubmittedAt).IsRequired();
            entity.Property(x => x.Status)
                .HasConversion(
                    v => v.ToString(),
                    v => Enum.Parse<SubmissionStatus>(v))
                .HasMaxLength(20)
                .IsRequired();
            entity.Property(x => x.Score).HasPrecision(5, 2);
            entity.Property(x => x.Feedback).HasMaxLength(2000);

            entity.HasOne(x => x.Assignment)
                .WithMany(a => a.Submissions)
                .HasForeignKey(x => x.AssignmentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.Student)
                .WithMany(s => s.Submissions)
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new { x.StudentId, x.SubmittedAt });
            entity.HasIndex(x => x.AssignmentId);
            entity.HasIndex(x => x.Status);
        });
    }
}

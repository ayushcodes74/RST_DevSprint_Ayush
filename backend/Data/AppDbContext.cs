using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Data;

/// <summary>
/// Entity Framework Core database context for ExamSphere (PostgreSQL).
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<Examination> Examinations => Set<Examination>();
    public DbSet<ExamQuestion> ExamQuestions => Set<ExamQuestion>();
    public DbSet<ExamAssignment> ExamAssignments => Set<ExamAssignment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.Entity<Subject>(entity =>
        {
            entity.HasIndex(s => s.Code).IsUnique();
        });

        modelBuilder.Entity<Question>(entity =>
        {
            entity.Property(q => q.CorrectOption).HasConversion<string>().HasMaxLength(5);
            entity.Property(q => q.Difficulty).HasConversion<string>().HasMaxLength(20);

            entity.HasOne(q => q.Subject)
                  .WithMany(s => s.Questions)
                  .HasForeignKey(q => q.SubjectId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(q => q.CreatedByUser)
                  .WithMany()
                  .HasForeignKey(q => q.CreatedByUserId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Examination>(entity =>
        {
            entity.HasOne(e => e.Subject)
                  .WithMany(s => s.Examinations)
                  .HasForeignKey(e => e.SubjectId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.CreatedByUser)
                  .WithMany(u => u.CreatedExaminations)
                  .HasForeignKey(e => e.CreatedByUserId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamQuestion>(entity =>
        {
            entity.HasIndex(eq => new { eq.ExaminationId, eq.QuestionId }).IsUnique();

            entity.HasOne(eq => eq.Examination)
                  .WithMany(e => e.ExamQuestions)
                  .HasForeignKey(eq => eq.ExaminationId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(eq => eq.Question)
                  .WithMany(q => q.ExamQuestions)
                  .HasForeignKey(eq => eq.QuestionId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamAssignment>(entity =>
        {
            entity.HasIndex(ea => new { ea.ExaminationId, ea.StudentId }).IsUnique();
            entity.Property(ea => ea.Status).HasConversion<string>().HasMaxLength(20);

            entity.HasOne(ea => ea.Examination)
                  .WithMany(e => e.ExamAssignments)
                  .HasForeignKey(ea => ea.ExaminationId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ea => ea.Student)
                  .WithMany(u => u.ExamAssignments)
                  .HasForeignKey(ea => ea.StudentId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}

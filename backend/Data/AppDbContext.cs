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
    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
    public DbSet<StudentAnswer> StudentAnswers => Set<StudentAnswer>();
    public DbSet<ExamActivityLog> ExamActivityLogs => Set<ExamActivityLog>();
    public DbSet<ExamActivityReviewAudit> ExamActivityReviewAudits => Set<ExamActivityReviewAudit>();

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

        modelBuilder.Entity<ExamAttempt>(entity =>
        {
            entity.HasIndex(a => new { a.ExaminationId, a.StudentId }).IsUnique();
            entity.HasIndex(a => a.ExamAssignmentId).IsUnique();
            entity.HasIndex(a => new { a.Status, a.DeadlineUtc });
            entity.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);

            entity.HasOne(a => a.ExamAssignment)
                  .WithMany()
                  .HasForeignKey(a => a.ExamAssignmentId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(a => a.Examination)
                  .WithMany()
                  .HasForeignKey(a => a.ExaminationId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(a => a.Student)
                  .WithMany()
                  .HasForeignKey(a => a.StudentId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StudentAnswer>(entity =>
        {
            entity.HasIndex(sa => new { sa.ExamAttemptId, sa.QuestionId }).IsUnique();
            entity.Property(sa => sa.SelectedOption).HasConversion<string>().HasMaxLength(5);

            entity.HasOne(sa => sa.ExamAttempt)
                  .WithMany(a => a.Answers)
                  .HasForeignKey(sa => sa.ExamAttemptId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(sa => sa.Question)
                  .WithMany()
                  .HasForeignKey(sa => sa.QuestionId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamActivityLog>(entity =>
        {
            entity.HasIndex(al => new { al.ExamAttemptId, al.OccurredAtUtc });
            entity.HasIndex(al => new { al.ExaminationId, al.StudentId, al.OccurredAtUtc });
            entity.HasIndex(al => new { al.ExamAttemptId, al.EventType, al.OccurredAtUtc });
            entity.HasIndex(al => new { al.ExamAttemptId, al.ClientEventId }).IsUnique();
            entity.Property(al => al.EventType).HasConversion<string>().HasMaxLength(30);
            entity.Property(al => al.ReviewStatus).HasConversion<string>().HasMaxLength(25);

            entity.HasOne(al => al.ReviewedByUser)
                  .WithMany()
                  .HasForeignKey(al => al.ReviewedByUserId)
                  .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(al => al.ExamAttempt)
                  .WithMany()
                  .HasForeignKey(al => al.ExamAttemptId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(al => al.Examination)
                  .WithMany()
                  .HasForeignKey(al => al.ExaminationId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(al => al.Student)
                  .WithMany()
                  .HasForeignKey(al => al.StudentId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExamActivityReviewAudit>(entity =>
        {
            entity.HasIndex(ra => new { ra.ExamActivityLogId, ra.ReviewedAtUtc });
            entity.Property(ra => ra.PreviousStatus).HasConversion<string>().HasMaxLength(25);
            entity.Property(ra => ra.NewStatus).HasConversion<string>().HasMaxLength(25);

            entity.HasOne(ra => ra.ExamActivityLog)
                  .WithMany(al => al.ReviewAudits)
                  .HasForeignKey(ra => ra.ExamActivityLogId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ra => ra.ReviewerUser)
                  .WithMany()
                  .HasForeignKey(ra => ra.ReviewerUserId)
                  .OnDelete(DeleteBehavior.Restrict);
        });
    }
}

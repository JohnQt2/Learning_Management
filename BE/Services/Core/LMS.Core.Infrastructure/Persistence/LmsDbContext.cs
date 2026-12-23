using LMS.Constants;
using LMS.Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LMS.Core.Infrastructure.Persistence;

public class LmsDbContext : DbContext
{
    public LmsDbContext(DbContextOptions<LmsDbContext> options) : base(options) { }
    protected LmsDbContext(DbContextOptions options) : base(options) { }
    public DbSet<User> Users => Set<User>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<LearningMaterial> LearningMaterials => Set<LearningMaterial>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<AnswerOption> AnswerOptions => Set<AnswerOption>();
    public DbSet<Quiz> Quizzes => Set<Quiz>();
    public DbSet<QuizQuestion> QuizQuestions => Set<QuizQuestion>();
    public DbSet<QuizAttempt> QuizAttempts => Set<QuizAttempt>();
    public DbSet<StudentAnswer> StudentAnswers => Set<StudentAnswer>();
    public DbSet<MaterialRecommendation> MaterialRecommendations => Set<MaterialRecommendation>();
    public DbSet<AIGenerationLog> AIGenerationLogs => Set<AIGenerationLog>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<CourseResource> CourseResources => Set<CourseResource>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<AssignmentSubmission> AssignmentSubmissions => Set<AssignmentSubmission>();
    public DbSet<SubmissionFile> SubmissionFiles => Set<SubmissionFile>();
    public DbSet<GradeItem> GradeItems => Set<GradeItem>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        base.OnModelCreating(m);
        m.Entity<User>().HasIndex(x => x.Username).IsUnique();
        m.Entity<Course>().HasIndex(x => x.Code).IsUnique();
        m.Entity<Course>().HasIndex(x => x.JoinCode).IsUnique();
        m.Entity<Enrollment>().HasIndex(x => new { x.CourseId, x.StudentId }).IsUnique();
        // Nhiều lượt làm (FR25): mỗi (Quiz, sinh viên, lượt) là duy nhất; bài cũ nhận AttemptNo = 1.
        m.Entity<QuizAttempt>().HasIndex(x => new { x.QuizId, x.StudentId, x.AttemptNo }).IsUnique();
        m.Entity<QuizAttempt>().Property(x => x.AttemptNo).HasDefaultValue(1);
        m.Entity<QuizAttempt>().Property(x => x.Status).IsConcurrencyToken();
        m.Entity<QuizQuestion>().HasKey(x => new { x.QuizId, x.QuestionId });
        m.Entity<QuizAttempt>().Property(x => x.Score).HasPrecision(5, 2);
        m.Entity<User>().Property(x => x.Username).HasMaxLength(80).IsRequired();
        m.Entity<User>().Property(x => x.Role).HasMaxLength(20).IsRequired();
        m.Entity<User>().Property(x => x.Email).HasMaxLength(254);
        m.Entity<User>().Property(x => x.SecurityVersion).IsConcurrencyToken().HasDefaultValue(0);
        m.Entity<Course>().Property(x => x.Code).HasMaxLength(40).IsRequired();
        m.Entity<Course>().Property(x => x.JoinCode).HasMaxLength(12).IsRequired();
        m.Entity<Question>().Property(x => x.Status).HasMaxLength(20).IsConcurrencyToken();
        m.Entity<Question>().Property(x => x.Difficulty).HasMaxLength(20);
        m.Entity<Quiz>().Property(x => x.Status).HasMaxLength(20).IsConcurrencyToken();
        m.Entity<Quiz>().Property(x => x.Revision).HasDefaultValue(0).IsConcurrencyToken();
        m.Entity<Quiz>().Property(x => x.Description).HasMaxLength(2000).HasDefaultValue("");
        m.Entity<Quiz>().Property(x => x.MaxAttempts).HasDefaultValue(1);
        m.Entity<Quiz>().Property(x => x.GradingMethod).HasMaxLength(20).HasDefaultValue(GradingMethod.Highest);
        m.Entity<Quiz>().Property(x => x.PassGrade).HasPrecision(5, 2);
        m.Entity<Quiz>().Property(x => x.ShuffleQuestions).HasDefaultValue(false);
        m.Entity<Quiz>().Property(x => x.ShuffleOptions).HasDefaultValue(false);
        m.Entity<Quiz>().Property(x => x.ReviewShowDetails).HasDefaultValue(true);
        m.Entity<Quiz>().Property(x => x.ReviewShowAnswers).HasDefaultValue(true);
        m.Entity<Announcement>().Property(x => x.Title).HasMaxLength(200).IsRequired();
        m.Entity<Announcement>().Property(x => x.Body).HasMaxLength(10000).IsRequired();
        m.Entity<Announcement>().HasIndex(x => new { x.CourseId, x.CreatedAt });
        m.Entity<CourseResource>().Property(x => x.Kind).HasMaxLength(20).IsRequired();
        m.Entity<CourseResource>().Property(x => x.Title).HasMaxLength(200).IsRequired();
        m.Entity<CourseResource>().Property(x => x.Url).HasMaxLength(2000).IsRequired();
        m.Entity<CourseResource>().Property(x => x.Description).HasMaxLength(2000);
        m.Entity<Assignment>().Property(x => x.Title).HasMaxLength(200).IsRequired();
        m.Entity<Assignment>().Property(x => x.Description).HasMaxLength(10000);
        m.Entity<Assignment>().Property(x => x.MaxGrade).HasPrecision(6, 2);
        m.Entity<AssignmentSubmission>().HasIndex(x => new { x.AssignmentId, x.StudentId }).IsUnique();
        m.Entity<AssignmentSubmission>().Property(x => x.Status).HasMaxLength(20).IsRequired();
        m.Entity<AssignmentSubmission>().Property(x => x.Text).HasMaxLength(20000);
        m.Entity<AssignmentSubmission>().Property(x => x.Feedback).HasMaxLength(5000);
        m.Entity<AssignmentSubmission>().Property(x => x.Grade).HasPrecision(6, 2);
        m.Entity<SubmissionFile>().Property(x => x.OriginalName).HasMaxLength(180).IsRequired();
        m.Entity<SubmissionFile>().Property(x => x.StoredName).HasMaxLength(64).IsRequired();
        m.Entity<SubmissionFile>().Property(x => x.ContentType).HasMaxLength(150);
        m.Entity<GradeItem>().Property(x => x.SourceType).HasMaxLength(20).IsRequired();
        m.Entity<GradeItem>().Property(x => x.Weight).HasPrecision(6, 2);
        m.Entity<GradeItem>().HasIndex(x => new { x.CourseId, x.SourceType, x.SourceId }).IsUnique();
        m.Entity<LearningMaterial>().Property(x => x.FileFormat).HasMaxLength(16).HasDefaultValue("");
        m.Entity<LearningMaterial>().Property(x => x.ContentType).HasMaxLength(150).HasDefaultValue("");
        m.Entity<LearningMaterial>().Property(x => x.ExtractionStatus).HasMaxLength(30).HasDefaultValue("Legacy");
        m.Entity<LearningMaterial>().Property(x => x.ExtractionMessage).HasMaxLength(500).HasDefaultValue("");
        m.Entity<LearningMaterial>().Property(x => x.IsDeleted).HasDefaultValue(false).IsConcurrencyToken();

        // Prevent SQL Server multiple-cascade-path errors and protect historical results.
        foreach (var fk in m.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }
}

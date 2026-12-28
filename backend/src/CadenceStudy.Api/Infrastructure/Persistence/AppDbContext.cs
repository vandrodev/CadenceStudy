using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<BetaInvite> BetaInvites => Set<BetaInvite>();
    public DbSet<StudyPlan> StudyPlans => Set<StudyPlan>();
    public DbSet<StudyTopic> StudyTopics => Set<StudyTopic>();
    public DbSet<StudyConcept> StudyConcepts => Set<StudyConcept>();
    public DbSet<ConceptPrerequisite> ConceptPrerequisites => Set<ConceptPrerequisite>();
    public DbSet<ConceptLesson> ConceptLessons => Set<ConceptLesson>();
    public DbSet<ConceptQuizQuestion> QuizQuestions => Set<ConceptQuizQuestion>();
    public DbSet<QuizSession> QuizSessions => Set<QuizSession>();
    public DbSet<QuizSessionQuestion> QuizSessionQuestions => Set<QuizSessionQuestion>();
    public DbSet<QuizAttempt> QuizAttempts => Set<QuizAttempt>();
    public DbSet<ReviewLog> ReviewLogs => Set<ReviewLog>();
    public DbSet<ConceptReviewLog> ConceptReviewLogs => Set<ConceptReviewLog>();
    public DbSet<AiUsageLog> AiUsageLogs => Set<AiUsageLog>();
    public DbSet<SystemSettings> SystemSettings => Set<SystemSettings>();
    public DbSet<AdminAuditLog> AdminAuditLogs => Set<AdminAuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}

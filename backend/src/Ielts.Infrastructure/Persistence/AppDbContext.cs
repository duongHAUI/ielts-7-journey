using Ielts.Application.Common;
using Ielts.Domain.Analytics;
using Ielts.Domain.Common;
using Ielts.Domain.Learning;
using Ielts.Domain.Speaking;
using Ielts.Domain.Tests;
using Ielts.Domain.Users;
using Ielts.Domain.Vocabulary;
using Ielts.Domain.Writing;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Ielts.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options, TimeProvider clock)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options), IAppDbContext
{
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<UserPreferences> UserPreferences => Set<UserPreferences>();

    public DbSet<LearningStage> LearningStages => Set<LearningStage>();
    public DbSet<LearningModule> LearningModules => Set<LearningModule>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<LessonContent> LessonContents => Set<LessonContent>();
    public DbSet<LessonProgress> LessonProgress => Set<LessonProgress>();
    public DbSet<UserRoadmap> UserRoadmaps => Set<UserRoadmap>();
    public DbSet<DailyStudyPlan> DailyStudyPlans => Set<DailyStudyPlan>();
    public DbSet<DailyStudyTask> DailyStudyTasks => Set<DailyStudyTask>();
    public DbSet<StudySession> StudySessions => Set<StudySession>();

    public DbSet<VocabularyItem> VocabularyItems => Set<VocabularyItem>();
    public DbSet<VocabularyExample> VocabularyExamples => Set<VocabularyExample>();
    public DbSet<UserVocabulary> UserVocabulary => Set<UserVocabulary>();
    public DbSet<VocabularyReview> VocabularyReviews => Set<VocabularyReview>();
    public DbSet<VocabularyQuizAttempt> VocabularyQuizAttempts => Set<VocabularyQuizAttempt>();

    public DbSet<WritingPrompt> WritingPrompts => Set<WritingPrompt>();
    public DbSet<WritingSubmission> WritingSubmissions => Set<WritingSubmission>();
    public DbSet<WritingRevision> WritingRevisions => Set<WritingRevision>();
    public DbSet<WritingEvaluation> WritingEvaluations => Set<WritingEvaluation>();
    public DbSet<WritingCorrection> WritingCorrections => Set<WritingCorrection>();
    public DbSet<WritingTutorMessage> WritingTutorMessages => Set<WritingTutorMessage>();

    public DbSet<SpeakingQuestion> SpeakingQuestions => Set<SpeakingQuestion>();
    public DbSet<SpeakingSession> SpeakingSessions => Set<SpeakingSession>();
    public DbSet<SpeakingTurn> SpeakingTurns => Set<SpeakingTurn>();
    public DbSet<SpeakingTranscript> SpeakingTranscripts => Set<SpeakingTranscript>();
    public DbSet<SpeakingEvaluation> SpeakingEvaluations => Set<SpeakingEvaluation>();

    public DbSet<Test> Tests => Set<Test>();
    public DbSet<TestSection> TestSections => Set<TestSection>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<TestAttempt> TestAttempts => Set<TestAttempt>();
    public DbSet<TestAnswer> TestAnswers => Set<TestAnswer>();
    public DbSet<TestResult> TestResults => Set<TestResult>();

    public DbSet<SkillAssessment> SkillAssessments => Set<SkillAssessment>();
    public DbSet<LearningEvent> LearningEvents => Set<LearningEvent>();
    public DbSet<UserWeakness> UserWeaknesses => Set<UserWeakness>();
    public DbSet<Recommendation> Recommendations => Set<Recommendation>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        // Enums are stored as readable strings (safe to reorder, easy to query manually).
        b.Properties<Enum>().HaveConversion<string>().HaveMaxLength(40);
        b.Properties<decimal>().HavePrecision(4, 1);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Ids are generated client-side (Guid v7). Marking them as never store-generated makes EF
        // treat new entities discovered through navigations as Added instead of existing rows.
        foreach (var et in b.Model.GetEntityTypes().Where(t => typeof(Entity).IsAssignableFrom(t.ClrType)))
            b.Entity(et.ClrType).Property(nameof(Entity.Id)).ValueGeneratedNever();
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        StampTimestamps();
        return base.SaveChangesAsync(ct);
    }

    public override int SaveChanges()
    {
        StampTimestamps();
        return base.SaveChanges();
    }

    private void StampTimestamps()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is Entity e)
            {
                if (entry.State == EntityState.Added)
                {
                    if (e.CreatedAt == default) e.CreatedAt = now;
                    e.UpdatedAt = now;
                }
                else if (entry.State == EntityState.Modified)
                {
                    e.UpdatedAt = now;
                }
            }
            else if (entry.Entity is AppUser u)
            {
                if (entry.State == EntityState.Added && u.CreatedAt == default) u.CreatedAt = now;
                if (entry.State is EntityState.Added or EntityState.Modified) u.UpdatedAt = now;
            }
        }
    }
}

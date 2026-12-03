using Ielts.Domain.Analytics;
using Ielts.Domain.Learning;
using Ielts.Domain.Speaking;
using Ielts.Domain.Tests;
using Ielts.Domain.Users;
using Ielts.Domain.Vocabulary;
using Ielts.Domain.Writing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ielts.Infrastructure.Persistence;

// ---------- Users ----------
internal class AppUserConfig : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> b)
    {
        b.Property(x => x.DisplayName).HasMaxLength(80);
        b.HasOne(x => x.Profile).WithOne(x => x.User).HasForeignKey<UserProfile>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Preferences).WithOne(x => x.User).HasForeignKey<UserPreferences>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class UserProfileConfig : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> b)
    {
        b.HasIndex(x => x.UserId).IsUnique();
        b.Property(x => x.Purpose).HasMaxLength(200);
        b.Property(x => x.OnboardingStep).HasMaxLength(20);
    }
}

internal class UserPreferencesConfig : IEntityTypeConfiguration<UserPreferences>
{
    public void Configure(EntityTypeBuilder<UserPreferences> b)
    {
        b.HasIndex(x => x.UserId).IsUnique();
        b.Property(x => x.TimeZone).HasMaxLength(64);
    }
}

// ---------- Learning ----------
internal class LearningStageConfig : IEntityTypeConfiguration<LearningStage>
{
    public void Configure(EntityTypeBuilder<LearningStage> b)
    {
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => x.Order).IsUnique();
        b.Property(x => x.Code).HasMaxLength(40);
        b.Property(x => x.Title).HasMaxLength(120);
        b.Property(x => x.BandLabel).HasMaxLength(20);
        b.HasMany(x => x.Modules).WithOne(x => x.Stage).HasForeignKey(x => x.StageId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class LearningModuleConfig : IEntityTypeConfiguration<LearningModule>
{
    public void Configure(EntityTypeBuilder<LearningModule> b)
    {
        b.HasIndex(x => new { x.StageId, x.Order }).IsUnique();
        b.Property(x => x.Title).HasMaxLength(160);
        b.HasMany(x => x.Lessons).WithOne(x => x.Module).HasForeignKey(x => x.ModuleId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class LessonConfig : IEntityTypeConfiguration<Lesson>
{
    public void Configure(EntityTypeBuilder<Lesson> b)
    {
        b.HasIndex(x => x.Slug).IsUnique();
        b.HasIndex(x => new { x.ModuleId, x.Order });
        b.HasIndex(x => x.Tags).HasMethod("gin");
        b.Property(x => x.Slug).HasMaxLength(120);
        b.Property(x => x.Title).HasMaxLength(200);
        b.HasMany(x => x.Contents).WithOne(x => x.Lesson).HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class LessonContentConfig : IEntityTypeConfiguration<LessonContent>
{
    public void Configure(EntityTypeBuilder<LessonContent> b)
    {
        b.HasIndex(x => new { x.LessonId, x.Order });
        b.Property(x => x.BodyJson).HasColumnType("jsonb");
    }
}

internal class LessonProgressConfig : IEntityTypeConfiguration<LessonProgress>
{
    public void Configure(EntityTypeBuilder<LessonProgress> b)
    {
        b.HasIndex(x => new { x.UserId, x.LessonId }).IsUnique();
        b.HasIndex(x => new { x.UserId, x.Status });
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Lesson).WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class UserRoadmapConfig : IEntityTypeConfiguration<UserRoadmap>
{
    public void Configure(EntityTypeBuilder<UserRoadmap> b)
    {
        b.HasIndex(x => new { x.UserId, x.Version }).IsUnique();
        b.HasIndex(x => new { x.UserId, x.IsActive });
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class DailyStudyPlanConfig : IEntityTypeConfiguration<DailyStudyPlan>
{
    public void Configure(EntityTypeBuilder<DailyStudyPlan> b)
    {
        b.HasIndex(x => new { x.UserId, x.Date }).IsUnique();
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Tasks).WithOne(x => x.Plan).HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class DailyStudyTaskConfig : IEntityTypeConfiguration<DailyStudyTask>
{
    public void Configure(EntityTypeBuilder<DailyStudyTask> b)
    {
        b.Property(x => x.TargetType).HasMaxLength(30);
        b.Property(x => x.Title).HasMaxLength(200);
        b.HasIndex(x => new { x.PlanId, x.Order });
    }
}

internal class StudySessionConfig : IEntityTypeConfiguration<StudySession>
{
    public void Configure(EntityTypeBuilder<StudySession> b)
    {
        b.HasIndex(x => new { x.UserId, x.LocalDate });
        b.Property(x => x.Activity).HasMaxLength(40);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

// ---------- Vocabulary ----------
internal class VocabularyItemConfig : IEntityTypeConfiguration<VocabularyItem>
{
    public void Configure(EntityTypeBuilder<VocabularyItem> b)
    {
        b.HasIndex(x => new { x.Word, x.PartOfSpeech, x.OwnerUserId }).IsUnique().AreNullsDistinct(false);
        b.HasIndex(x => x.OwnerUserId);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.OwnerUserId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.Level, x.Topic });
        b.Property(x => x.Word).HasMaxLength(80);
        b.Property(x => x.Level).HasMaxLength(4);
        b.Property(x => x.Topic).HasMaxLength(60);
        b.HasMany(x => x.Examples).WithOne(x => x.Item).HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class UserVocabularyConfig : IEntityTypeConfiguration<UserVocabulary>
{
    public void Configure(EntityTypeBuilder<UserVocabulary> b)
    {
        b.HasIndex(x => new { x.UserId, x.ItemId }).IsUnique();
        b.HasIndex(x => new { x.UserId, x.DueAt });
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class VocabularyQuizAttemptConfig : IEntityTypeConfiguration<VocabularyQuizAttempt>
{
    public void Configure(EntityTypeBuilder<VocabularyQuizAttempt> b)
    {
        b.HasIndex(x => new { x.UserId, x.CreatedAt });
        b.Property(x => x.Mode).HasMaxLength(20);
        b.Property(x => x.QuestionsJson).HasColumnType("jsonb");
        b.Property(x => x.AnswersJson).HasColumnType("jsonb");
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class VocabularyReviewConfig : IEntityTypeConfiguration<VocabularyReview>
{
    public void Configure(EntityTypeBuilder<VocabularyReview> b)
    {
        b.HasIndex(x => new { x.UserId, x.CreatedAt });
        b.Property(x => x.Source).HasMaxLength(20);
        b.HasOne<UserVocabulary>().WithMany().HasForeignKey(x => x.UserVocabularyId).OnDelete(DeleteBehavior.Cascade);
    }
}

// ---------- Writing ----------
internal class WritingPromptConfig : IEntityTypeConfiguration<WritingPrompt>
{
    public void Configure(EntityTypeBuilder<WritingPrompt> b)
    {
        b.HasIndex(x => new { x.Level, x.TaskType });
        b.HasIndex(x => x.Slug).IsUnique();
        b.Property(x => x.Slug).HasMaxLength(120);
        b.Property(x => x.Title).HasMaxLength(200);
        b.Property(x => x.VisualJson).HasColumnType("jsonb");
    }
}

internal class WritingSubmissionConfig : IEntityTypeConfiguration<WritingSubmission>
{
    public void Configure(EntityTypeBuilder<WritingSubmission> b)
    {
        b.HasIndex(x => new { x.UserId, x.UpdatedAt });
        b.HasQueryFilter(x => x.DeletedAt == null);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Prompt).WithMany().HasForeignKey(x => x.PromptId).OnDelete(DeleteBehavior.SetNull);
        b.HasMany(x => x.Revisions).WithOne(x => x.Submission).HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Evaluations).WithOne(x => x.Submission).HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class WritingRevisionConfig : IEntityTypeConfiguration<WritingRevision>
{
    public void Configure(EntityTypeBuilder<WritingRevision> b)
    {
        b.HasIndex(x => new { x.SubmissionId, x.VersionNumber }).IsUnique();
        b.HasQueryFilter(x => x.Submission!.DeletedAt == null);
    }
}

internal class WritingEvaluationConfig : IEntityTypeConfiguration<WritingEvaluation>
{
    public void Configure(EntityTypeBuilder<WritingEvaluation> b)
    {
        b.HasIndex(x => new { x.SubmissionId, x.CreatedAt });
        b.Property(x => x.NextExercisesJson).HasColumnType("jsonb");
        b.Property(x => x.VocabularyJson).HasColumnType("jsonb");
        b.Property(x => x.GrammarJson).HasColumnType("jsonb");
        b.Property(x => x.StructureJson).HasColumnType("jsonb");
        b.Property(x => x.PlanJson).HasColumnType("jsonb");
        b.HasQueryFilter(x => x.Submission!.DeletedAt == null);
        b.HasMany(x => x.Corrections).WithOne(x => x.Evaluation).HasForeignKey(x => x.EvaluationId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class WritingTutorMessageConfig : IEntityTypeConfiguration<WritingTutorMessage>
{
    public void Configure(EntityTypeBuilder<WritingTutorMessage> b)
    {
        b.HasIndex(x => new { x.SubmissionId, x.CreatedAt });
        b.Property(x => x.Role).HasMaxLength(16);
        b.HasOne(x => x.Submission).WithMany().HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Cascade);
        b.HasQueryFilter(x => x.Submission!.DeletedAt == null);
    }
}

internal class WritingCorrectionConfig : IEntityTypeConfiguration<WritingCorrection>
{
    public void Configure(EntityTypeBuilder<WritingCorrection> b)
    {
        b.HasIndex(x => new { x.EvaluationId, x.Order });
        b.Property(x => x.Category).HasMaxLength(40);
        b.HasQueryFilter(x => x.Evaluation!.Submission!.DeletedAt == null);
    }
}

// ---------- Speaking ----------
internal class SpeakingQuestionConfig : IEntityTypeConfiguration<SpeakingQuestion>
{
    public void Configure(EntityTypeBuilder<SpeakingQuestion> b)
    {
        b.HasIndex(x => new { x.Mode, x.Part, x.Topic });
        b.HasIndex(x => x.Slug).IsUnique();
        b.Property(x => x.Slug).HasMaxLength(120);
        b.Property(x => x.Topic).HasMaxLength(80);
    }
}

internal class SpeakingSessionConfig : IEntityTypeConfiguration<SpeakingSession>
{
    public void Configure(EntityTypeBuilder<SpeakingSession> b)
    {
        b.HasIndex(x => new { x.UserId, x.StartedAt });
        b.Property(x => x.Topic).HasMaxLength(120);
        b.HasQueryFilter(x => x.DeletedAt == null);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Turns).WithOne(x => x.Session).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Transcript).WithOne(x => x.Session).HasForeignKey<SpeakingTranscript>(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Evaluations).WithOne(x => x.Session).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class SpeakingTurnConfig : IEntityTypeConfiguration<SpeakingTurn>
{
    public void Configure(EntityTypeBuilder<SpeakingTurn> b)
    {
        b.HasIndex(x => new { x.SessionId, x.Order }).IsUnique();
        b.Property(x => x.AudioKey).HasMaxLength(300);
        b.Property(x => x.PronunciationJson).HasColumnType("jsonb");
        b.HasQueryFilter(x => x.Session!.DeletedAt == null);
    }
}

internal class SpeakingTranscriptConfig : IEntityTypeConfiguration<SpeakingTranscript>
{
    public void Configure(EntityTypeBuilder<SpeakingTranscript> b)
    {
        b.HasIndex(x => x.SessionId).IsUnique();
        b.HasQueryFilter(x => x.Session!.DeletedAt == null);
    }
}

internal class SpeakingEvaluationConfig : IEntityTypeConfiguration<SpeakingEvaluation>
{
    public void Configure(EntityTypeBuilder<SpeakingEvaluation> b)
    {
        b.HasIndex(x => new { x.SessionId, x.CreatedAt });
        b.Property(x => x.CorrectionsJson).HasColumnType("jsonb");
        b.Property(x => x.SampleAnswersJson).HasColumnType("jsonb");
        b.HasQueryFilter(x => x.Session!.DeletedAt == null);
    }
}

// ---------- Tests ----------
internal class TestConfig : IEntityTypeConfiguration<Test>
{
    public void Configure(EntityTypeBuilder<Test> b)
    {
        b.HasIndex(x => x.Slug).IsUnique();
        b.HasIndex(x => new { x.Category, x.IsPublished });
        b.HasIndex(x => x.Level);
        b.Property(x => x.Level).HasMaxLength(20);
        b.Property(x => x.Format).HasMaxLength(20);
        b.Property(x => x.Slug).HasMaxLength(120);
        b.Property(x => x.Title).HasMaxLength(200);
        b.Property(x => x.ScoringConfigJson).HasColumnType("jsonb");
        b.HasMany(x => x.Sections).WithOne(x => x.Test).HasForeignKey(x => x.TestId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class TestSectionConfig : IEntityTypeConfiguration<TestSection>
{
    public void Configure(EntityTypeBuilder<TestSection> b)
    {
        b.HasIndex(x => new { x.TestId, x.Order }).IsUnique();
        b.HasMany(x => x.Questions).WithOne(x => x.Section).HasForeignKey(x => x.SectionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class QuestionConfig : IEntityTypeConfiguration<Question>
{
    public void Configure(EntityTypeBuilder<Question> b)
    {
        b.HasIndex(x => new { x.SectionId, x.Order });
        b.Property(x => x.MetaJson).HasColumnType("jsonb");
        b.HasMany(x => x.Options).WithOne(x => x.Question).HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class QuestionOptionConfig : IEntityTypeConfiguration<QuestionOption>
{
    public void Configure(EntityTypeBuilder<QuestionOption> b)
    {
        b.HasIndex(x => new { x.QuestionId, x.Key }).IsUnique();
        b.Property(x => x.Key).HasMaxLength(10);
    }
}

internal class TestAttemptConfig : IEntityTypeConfiguration<TestAttempt>
{
    public void Configure(EntityTypeBuilder<TestAttempt> b)
    {
        b.HasIndex(x => new { x.UserId, x.TestId, x.Status });
        b.HasIndex(x => new { x.UserId, x.StartedAt });
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Test).WithMany().HasForeignKey(x => x.TestId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Answers).WithOne(x => x.Attempt).HasForeignKey(x => x.AttemptId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Result).WithOne(x => x.Attempt).HasForeignKey<TestResult>(x => x.AttemptId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class TestAnswerConfig : IEntityTypeConfiguration<TestAnswer>
{
    public void Configure(EntityTypeBuilder<TestAnswer> b)
    {
        b.HasIndex(x => new { x.AttemptId, x.QuestionId }).IsUnique();
        b.HasOne(x => x.Question).WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal class TestResultConfig : IEntityTypeConfiguration<TestResult>
{
    public void Configure(EntityTypeBuilder<TestResult> b)
    {
        b.HasIndex(x => x.AttemptId).IsUnique();
        b.Property(x => x.SkillScoresJson).HasColumnType("jsonb");
        b.Property(x => x.WeaknessesJson).HasColumnType("jsonb");
        b.Property(x => x.PendingJson).HasColumnType("jsonb");
    }
}

// ---------- Analytics ----------
internal class SkillAssessmentConfig : IEntityTypeConfiguration<SkillAssessment>
{
    public void Configure(EntityTypeBuilder<SkillAssessment> b)
    {
        b.HasIndex(x => new { x.UserId, x.Skill, x.AssessedAt });
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class LearningEventConfig : IEntityTypeConfiguration<LearningEvent>
{
    public void Configure(EntityTypeBuilder<LearningEvent> b)
    {
        b.HasIndex(x => new { x.UserId, x.OccurredAt });
        b.Property(x => x.Type).HasMaxLength(60);
        b.Property(x => x.PayloadJson).HasColumnType("jsonb");
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class UserWeaknessConfig : IEntityTypeConfiguration<UserWeakness>
{
    public void Configure(EntityTypeBuilder<UserWeakness> b)
    {
        b.HasIndex(x => new { x.UserId, x.Tag }).IsUnique();
        b.HasIndex(x => new { x.UserId, x.Status, x.ErrorCount });
        b.Property(x => x.Tag).HasMaxLength(80);
        b.Property(x => x.Label).HasMaxLength(160);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class RecommendationConfig : IEntityTypeConfiguration<Recommendation>
{
    public void Configure(EntityTypeBuilder<Recommendation> b)
    {
        b.HasIndex(x => new { x.UserId, x.Status, x.Priority });
        b.Property(x => x.Type).HasMaxLength(30);
        b.Property(x => x.Tag).HasMaxLength(80);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Lesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.SetNull);
    }
}

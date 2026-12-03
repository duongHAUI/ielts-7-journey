using Ielts.Domain.Analytics;
using Ielts.Domain.Learning;
using Ielts.Domain.Speaking;
using Ielts.Domain.Tests;
using Ielts.Domain.Users;
using Ielts.Domain.Vocabulary;
using Ielts.Domain.Writing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Ielts.Application.Common;

public interface IAppDbContext
{
    DbSet<AppUser> Users { get; }
    DbSet<UserProfile> UserProfiles { get; }
    DbSet<UserPreferences> UserPreferences { get; }

    DbSet<LearningStage> LearningStages { get; }
    DbSet<LearningModule> LearningModules { get; }
    DbSet<Lesson> Lessons { get; }
    DbSet<LessonContent> LessonContents { get; }
    DbSet<LessonProgress> LessonProgress { get; }
    DbSet<UserRoadmap> UserRoadmaps { get; }
    DbSet<DailyStudyPlan> DailyStudyPlans { get; }
    DbSet<DailyStudyTask> DailyStudyTasks { get; }
    DbSet<StudySession> StudySessions { get; }

    DbSet<VocabularyItem> VocabularyItems { get; }
    DbSet<VocabularyExample> VocabularyExamples { get; }
    DbSet<UserVocabulary> UserVocabulary { get; }
    DbSet<VocabularyReview> VocabularyReviews { get; }
    DbSet<VocabularyQuizAttempt> VocabularyQuizAttempts { get; }

    DbSet<WritingPrompt> WritingPrompts { get; }
    DbSet<WritingSubmission> WritingSubmissions { get; }
    DbSet<WritingRevision> WritingRevisions { get; }
    DbSet<WritingEvaluation> WritingEvaluations { get; }
    DbSet<WritingCorrection> WritingCorrections { get; }
    DbSet<WritingTutorMessage> WritingTutorMessages { get; }

    DbSet<SpeakingQuestion> SpeakingQuestions { get; }
    DbSet<SpeakingSession> SpeakingSessions { get; }
    DbSet<SpeakingTurn> SpeakingTurns { get; }
    DbSet<SpeakingTranscript> SpeakingTranscripts { get; }
    DbSet<SpeakingEvaluation> SpeakingEvaluations { get; }

    DbSet<Test> Tests { get; }
    DbSet<TestSection> TestSections { get; }
    DbSet<Question> Questions { get; }
    DbSet<QuestionOption> QuestionOptions { get; }
    DbSet<TestAttempt> TestAttempts { get; }
    DbSet<TestAnswer> TestAnswers { get; }
    DbSet<TestResult> TestResults { get; }

    DbSet<SkillAssessment> SkillAssessments { get; }
    DbSet<LearningEvent> LearningEvents { get; }
    DbSet<UserWeakness> UserWeaknesses { get; }
    DbSet<Recommendation> Recommendations { get; }

    DatabaseFacade Database { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

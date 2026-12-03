using Ielts.Application.Analytics;
using Ielts.Application.Learning;
using Ielts.Application.Onboarding;
using Ielts.Application.Tests;
using Ielts.Application.Users;
using Microsoft.Extensions.DependencyInjection;

namespace Ielts.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IUserClock, UserClock>();
        services.AddScoped<IStudyTracker, StudyTracker>();
        services.AddScoped<IWeaknessTracker, WeaknessTracker>();
        services.AddScoped<ILessonRecommender, LessonRecommender>();

        services.AddScoped<ITestService, TestService>();
        services.AddScoped<IPracticeService, PracticeService>();
        services.AddScoped<ITestSubmittedHandler, PlacementSubmittedHandler>();

        services.AddScoped<IRoadmapService, RoadmapService>();
        services.AddScoped<ILessonService, LessonService>();
        services.AddScoped<IDailyPlanService, DailyPlanService>();
        services.AddScoped<IOnboardingService, OnboardingService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<Vocabulary.IVocabularyService, Vocabulary.VocabularyService>();
        services.AddScoped<Writing.ILearnerContextProvider, Writing.LearnerContextProvider>();
        services.AddScoped<Writing.IWritingEvaluationService, Writing.WritingEvaluationService>();
        services.AddScoped<Writing.IWritingTutorService, Writing.WritingTutorService>();
        services.AddScoped<Writing.IWritingService, Writing.WritingService>();
        return services;
    }
}

using System.Net;
using System.Text.Json;

namespace Ielts.Tests.Integration;

[Collection("api")]
public class OnboardingFlowTests(ApiFactory factory)
{
    private static async Task<HttpClient> OnboardAsync(ApiFactory f, bool takePlacement)
    {
        var c = await f.CreateUserAsync();
        (await c.PutJsonAsync("/api/onboarding/profile", new
        {
            selfReportedLevel = "Beginner", targetBand = 7.0, dailyMinutes = 45, studyDaysPerWeek = 5, weaknesses = new[] { "writing" },
        })).EnsureSuccessStatusCode();

        if (takePlacement)
        {
            var att = await (await c.PostJsonAsync("/api/onboarding/placement/start")).JsonAsync();
            (await c.PostJsonAsync($"/api/tests/attempts/{att.GetProperty("id").GetString()}/submit")).EnsureSuccessStatusCode();
        }
        else (await c.PostJsonAsync("/api/onboarding/placement/skip")).EnsureSuccessStatusCode();

        (await c.PostJsonAsync("/api/roadmap/generate", new { })).EnsureSuccessStatusCode();
        (await c.PostJsonAsync("/api/roadmap/confirm")).EnsureSuccessStatusCode();
        return c;
    }

    [Fact]
    public async Task Placement_submission_sets_level_and_moves_to_result_step()
    {
        var c = await factory.CreateUserAsync();
        var att = await (await c.PostJsonAsync("/api/onboarding/placement/start")).JsonAsync();
        var id = att.GetProperty("id").GetString();

        // Resuming returns the same attempt (refresh-safe)
        var again = await (await c.PostJsonAsync("/api/onboarding/placement/start")).JsonAsync();
        Assert.Equal(id, again.GetProperty("id").GetString());

        var result = await (await c.PostJsonAsync($"/api/tests/attempts/{id}/submit")).JsonAsync();
        Assert.Equal(result.GetProperty("totalAutoScored").GetInt32(), result.GetProperty("unanswered").GetInt32());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("overallBand").ValueKind); // placement never claims a band

        // Answers cannot change after submission
        var late = await c.PutJsonAsync($"/api/tests/attempts/{id}/answers", new { answers = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);

        var state = await (await c.GetAsync("/api/onboarding")).JsonAsync();
        Assert.Equal("result", state.GetProperty("step").GetString());
        var analysis = await (await c.GetAsync("/api/onboarding/analysis")).JsonAsync();
        Assert.Equal("Beginner", analysis.GetProperty("level").GetString());
        Assert.Contains(analysis.GetProperty("skills").EnumerateArray(), s => s.GetProperty("skill").GetString() == "Speaking" && s.GetProperty("status").GetString() == "not-assessed");
    }

    [Fact]
    public async Task Confirmed_roadmap_completes_onboarding_and_builds_today_plan()
    {
        var c = await OnboardAsync(factory, takePlacement: false);
        var me = await (await c.GetAsync("/api/auth/me")).JsonAsync();
        Assert.True(me.GetProperty("onboardingCompleted").GetBoolean());

        var roadmap = await (await c.GetAsync("/api/roadmap")).JsonAsync();
        var stages = roadmap.GetProperty("stages").EnumerateArray().ToList();
        Assert.Equal(6, stages.Count);
        Assert.Equal("Current", stages[0].GetProperty("state").GetString());
        Assert.Equal("Locked", stages[1].GetProperty("state").GetString());

        var plan = await (await c.GetAsync("/api/plan/today")).JsonAsync();
        var tasks = plan.GetProperty("tasks").EnumerateArray().ToList();
        Assert.NotEmpty(tasks);
        Assert.True(plan.GetProperty("totalMinutes").GetInt32() <= 45);

        // Same plan on refresh (persisted)
        var plan2 = await (await c.GetAsync("/api/plan/today")).JsonAsync();
        Assert.Equal(plan.GetProperty("id").GetString(), plan2.GetProperty("id").GetString());
    }

    [Fact]
    public async Task Lessons_unlock_in_order_and_quiz_is_graded_on_server()
    {
        var c = await OnboardAsync(factory, takePlacement: false);
        var roadmap = await (await c.GetAsync("/api/roadmap")).JsonAsync();
        var lessons = roadmap.GetProperty("stages")[0].GetProperty("modules")[0].GetProperty("lessons").EnumerateArray().ToList();
        var first = lessons[0];
        var second = lessons[1];
        Assert.Equal("Locked", second.GetProperty("state").GetString());

        // A locked lesson cannot be completed (stage 2 lesson)
        var stage2Lesson = roadmap.GetProperty("stages")[1].GetProperty("modules")[0].GetProperty("lessons")[0].GetProperty("id").GetString();
        var lockedRes = await c.PostJsonAsync("/api/progress/complete-lesson", new { lessonId = stage2Lesson, answers = new { }, timeSpentSeconds = 30 });
        Assert.Equal(HttpStatusCode.Conflict, lockedRes.StatusCode);

        // Quiz answers are never sent to the client
        var detail = await (await c.GetAsync($"/api/lessons/{first.GetProperty("slug").GetString()}")).JsonAsync();
        foreach (var b in detail.GetProperty("blocks").EnumerateArray().Where(b => b.GetProperty("kind").GetString() == "Quiz"))
            Assert.DoesNotContain("\"answer\"", b.GetProperty("bodyJson").GetString());

        // A fabricated "score" cannot be sent; empty answers fail
        var fail = await (await c.PostJsonAsync("/api/progress/complete-lesson", new { lessonId = first.GetProperty("id").GetString(), answers = new { }, timeSpentSeconds = 120 })).JsonAsync();
        Assert.Equal("NeedsReview", fail.GetProperty("status").GetString());

        var correct = fail.GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("key").GetString()!, i => i.GetProperty("answers")[0].GetString());
        var pass = await (await c.PostJsonAsync("/api/progress/complete-lesson", new { lessonId = first.GetProperty("id").GetString(), answers = correct, timeSpentSeconds = 120 })).JsonAsync();
        Assert.Equal("Completed", pass.GetProperty("status").GetString());
        Assert.Equal(100, pass.GetProperty("score").GetInt32());

        var after = await (await c.GetAsync("/api/roadmap")).JsonAsync();
        var secondNow = after.GetProperty("stages")[0].GetProperty("modules")[0].GetProperty("lessons")[1];
        Assert.Equal("Available", secondNow.GetProperty("state").GetString());

        var dash = await (await c.GetAsync("/api/dashboard")).JsonAsync();
        Assert.True(dash.GetProperty("totalMinutes").GetInt32() >= 4);
        Assert.Equal(1, dash.GetProperty("streak").GetProperty("current").GetInt32());
    }
}

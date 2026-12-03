using System.Net;
using System.Text.Json;

namespace Ielts.Tests.Integration;

[Collection("api")]
public class VocabularyApiTests(ApiFactory factory)
{
    [Fact]
    public async Task Review_schedules_words_and_quiz_answer_key_stays_on_server()
    {
        var c = await factory.CreateUserAsync();
        var queue = (await (await c.GetAsync("/api/vocabulary/review/queue?limit=6")).JsonAsync()).EnumerateArray().ToList();
        Assert.Equal(6, queue.Count);
        Assert.All(queue, q => Assert.True(q.GetProperty("isNew").GetBoolean()));

        foreach (var card in queue)
        {
            var r = await (await c.PostJsonAsync("/api/vocabulary/review", new { itemId = card.GetProperty("word").GetProperty("id").GetString(), rating = "Good", elapsedSeconds = 5 })).JsonAsync();
            Assert.Equal(1, r.GetProperty("word").GetProperty("state").GetProperty("intervalDays").GetInt32());
        }
        var summary = await (await c.GetAsync("/api/vocabulary/summary")).JsonAsync();
        Assert.Equal(6, summary.GetProperty("learned").GetInt32());
        Assert.Equal(6, summary.GetProperty("newToday").GetInt32());
        Assert.Equal(0, summary.GetProperty("dueNow").GetInt32());

        var quiz = await (await c.PostJsonAsync("/api/vocabulary/quiz", new { mode = "meaning", source = "learned", count = 5 })).JsonAsync();
        Assert.DoesNotContain("\"answer\"", quiz.GetRawText());

        // Answer everything wrong → all words come back due now and are counted as wrong
        var answers = quiz.GetProperty("questions").EnumerateArray().ToDictionary(q => q.GetProperty("id").GetString()!, _ => (string?)"__wrong__");
        var result = await (await c.PostJsonAsync($"/api/vocabulary/quiz/{quiz.GetProperty("attemptId").GetString()}/submit", new { answers, elapsedSeconds = 30 })).JsonAsync();
        Assert.Equal(0, result.GetProperty("correct").GetInt32());
        Assert.Equal(5, result.GetProperty("wordsToReview").GetArrayLength());

        var after = await (await c.GetAsync("/api/vocabulary/summary")).JsonAsync();
        Assert.Equal(5, after.GetProperty("dueNow").GetInt32());
    }

    [Fact]
    public async Task Quiz_attempts_and_personal_words_are_private()
    {
        var alice = await factory.CreateUserAsync();
        var bob = await factory.CreateUserAsync();
        var word = await (await alice.PostJsonAsync("/api/vocabulary/words", new { word = "alicequirk", partOfSpeech = "noun", meaningVi = "riêng" })).JsonAsync();
        var id = word.GetProperty("id").GetString();

        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/vocabulary/words/{id}")).StatusCode);
        var search = await (await bob.GetAsync("/api/vocabulary/words?search=alicequirk")).JsonAsync();
        Assert.Equal(0, search.GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await bob.DeleteAsync($"/api/vocabulary/words/{id}")).StatusCode);

        // Alice needs ≥4 learned words for a quiz
        var queue = (await (await alice.GetAsync("/api/vocabulary/review/queue?limit=4")).JsonAsync()).EnumerateArray();
        foreach (var card in queue)
            await alice.PostJsonAsync("/api/vocabulary/review", new { itemId = card.GetProperty("word").GetProperty("id").GetString(), rating = "Easy", elapsedSeconds = 1 });
        var quiz = await (await alice.PostJsonAsync("/api/vocabulary/quiz", new { mode = "word", source = "learned", count = 4 })).JsonAsync();
        var submit = await bob.PostJsonAsync($"/api/vocabulary/quiz/{quiz.GetProperty("attemptId").GetString()}/submit", new { answers = new { } });
        Assert.Equal(HttpStatusCode.NotFound, submit.StatusCode);
    }
}

[Collection("api")]
public class PracticeApiTests(ApiFactory factory)
{
    [Fact]
    public async Task Practice_mode_is_untimed_exam_mode_is_timed_and_results_include_evidence()
    {
        var c = await factory.CreateUserAsync();
        var tests = (await (await c.GetAsync("/api/tests?category=Listening&level=IELTS")).JsonAsync()).EnumerateArray().ToList();
        Assert.Equal(4, tests.Count);
        var id = tests.First(t => t.GetProperty("slug").GetString() == "listening-ielts-s1-library").GetProperty("id").GetString();

        var practice = await (await c.PostJsonAsync($"/api/tests/{id}/attempts?mode=Practice")).JsonAsync();
        Assert.Equal(JsonValueKind.Null, practice.GetProperty("expiresAt").ValueKind);
        var result = await (await c.PostJsonAsync($"/api/tests/attempts/{practice.GetProperty("id").GetString()}/submit")).JsonAsync();
        Assert.All(result.GetProperty("review").EnumerateArray(), q => Assert.False(string.IsNullOrEmpty(q.GetProperty("evidence").GetString())));
        Assert.Single(result.GetProperty("transcripts").EnumerateObject());

        var exam = await (await c.PostJsonAsync($"/api/tests/{id}/attempts?mode=Exam")).JsonAsync();
        Assert.NotEqual(JsonValueKind.Null, exam.GetProperty("expiresAt").ValueKind);

        // Transcript is never part of the test payload when recorded audio exists; here no audio → TTS script only.
        var detail = await (await c.GetAsync($"/api/tests/{id}")).JsonAsync();
        Assert.DoesNotContain("acceptedAnswers", detail.GetRawText());

        var summary = await (await c.GetAsync("/api/tests/practice/Listening/summary")).JsonAsync();
        Assert.Equal(1, summary.GetProperty("completedTests").GetInt32());
    }
}

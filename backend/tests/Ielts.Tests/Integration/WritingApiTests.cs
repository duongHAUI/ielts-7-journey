using System.Net;
using System.Text.Json;

namespace Ielts.Tests.Integration;

[Collection("api")]
public class WritingApiTests(ApiFactory factory)
{
    private const string Essay =
        "people is moving to big cities because there are more jobs. i think this trend have many advantages. " +
        "Firstly, cities offer better hospitals and schools. Secondly, young people can find a lot of informations and opportunities. " +
        "However, the cost of living is very high and the air is polluted. Although housing is expensive, but many people still choose cities. " +
        "For example, many students from rural provinces move to Hanoi to study and later find well-paid jobs there. " +
        "In conclusion, I believe the advantages outweigh the disadvantages because cities give people a better future and more chances to develop.";

    [Fact]
    public async Task Draft_autosave_versions_demo_evaluation_rewrite_and_isolation()
    {
        var c = await factory.CreateUserAsync();
        var prompts = (await (await c.GetAsync("/api/writing/prompts?level=IELTS&taskType=Task2")).JsonAsync()).EnumerateArray().ToList();
        Assert.NotEmpty(prompts);
        var promptId = prompts[0].GetProperty("id").GetString();

        var sub = await (await c.PostJsonAsync("/api/writing/submissions", new { promptId })).JsonAsync();
        var id = sub.GetProperty("id").GetString();
        Assert.False(sub.GetProperty("aiConfigured").GetBoolean());
        Assert.True(sub.GetProperty("demoAllowed").GetBoolean());

        // Same prompt again resumes the draft instead of creating a duplicate
        var again = await (await c.PostJsonAsync("/api/writing/submissions", new { promptId })).JsonAsync();
        Assert.Equal(id, again.GetProperty("id").GetString());

        // Too short to evaluate
        await c.PutJsonAsync($"/api/writing/submissions/{id}/text", new { text = "Too short.", mode = "autosave" });
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostJsonAsync($"/api/writing/submissions/{id}/evaluate")).StatusCode);

        var saved = await (await c.PutJsonAsync($"/api/writing/submissions/{id}/text", new { text = Essay, mode = "manual", note = "Bản 1" })).JsonAsync();
        Assert.True(saved.GetProperty("wordCount").GetInt32() > 80);

        var evaluated = await (await c.PostJsonAsync($"/api/writing/submissions/{id}/evaluate")).JsonAsync();
        Assert.Equal("Evaluated", evaluated.GetProperty("status").GetString());
        var ev = evaluated.GetProperty("latestEvaluation");
        Assert.True(ev.GetProperty("isDemo").GetBoolean());
        Assert.Equal("Task Response", ev.GetProperty("taskCriterionName").GetString());
        var corrections = ev.GetProperty("corrections").EnumerateArray().ToList();
        Assert.Contains(corrections, x => x.GetProperty("tag").GetString() == "grammar.subject-verb-agreement");

        // Evaluating the same unchanged version twice is refused
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostJsonAsync($"/api/writing/submissions/{id}/evaluate")).StatusCode);

        // Learner rewrites a sentence: new version, original evaluated revision kept
        var corr = corrections.First(x => x.GetProperty("original").GetString()!.Contains("people is", StringComparison.OrdinalIgnoreCase));
        await (await c.PostJsonAsync($"/api/writing/submissions/{id}/corrections/{corr.GetProperty("id").GetString()}/rewrite", new { text = "People are" })).JsonAsync();
        var afterRewrite = await (await c.GetAsync($"/api/writing/submissions/{id}")).JsonAsync();
        Assert.Contains("People are moving", afterRewrite.GetProperty("currentText").GetString());
        Assert.Equal("Draft", afterRewrite.GetProperty("status").GetString());
        var revisions = afterRewrite.GetProperty("revisions").EnumerateArray().ToList();
        Assert.True(revisions.Count >= 3);
        var submitRev = revisions.First(r => r.GetProperty("source").GetString() == "Submit");
        var oldText = await (await c.GetAsync($"/api/writing/submissions/{id}/revisions/{submitRev.GetProperty("id").GetString()}")).JsonAsync();
        Assert.Contains("people is moving", oldText.GetProperty("text").GetString());

        // Re-evaluate → previous error marked resolved
        var second = await (await c.PostJsonAsync($"/api/writing/submissions/{id}/evaluate")).JsonAsync();
        Assert.Equal(2, second.GetProperty("evaluationHistory").GetArrayLength());

        // Tutor works in demo mode and is stored
        var reply = await (await c.PostJsonAsync($"/api/writing/submissions/{id}/tutor", new { question = "Tại sao câu này sai?", sentence = "i think this trend have many advantages." })).JsonAsync();
        Assert.True(reply.GetProperty("isDemo").GetBoolean());
        Assert.Equal(2, (await (await c.GetAsync($"/api/writing/submissions/{id}/tutor")).JsonAsync()).GetArrayLength());

        var dash = await (await c.GetAsync("/api/writing/dashboard")).JsonAsync();
        Assert.Equal(1, dash.GetProperty("totalSubmissions").GetInt32());
        Assert.NotEmpty(dash.GetProperty("frequentErrors").EnumerateArray());

        // Another learner cannot see or evaluate it
        var other = await factory.CreateUserAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/writing/submissions/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostJsonAsync($"/api/writing/submissions/{id}/evaluate")).StatusCode);
    }
}

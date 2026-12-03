using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ielts.Tests.Integration;

[Collection("api")]
public class AuthTests(ApiFactory factory)
{
    [Fact]
    public async Task Protected_endpoints_require_a_session()
    {
        var anon = factory.CreateClient();
        foreach (var url in new[] { "/api/profile", "/api/dashboard", "/api/roadmap", "/api/plan/today", "/api/auth/me" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Register_login_logout_cycle()
    {
        var email = $"cycle{Guid.NewGuid():N}"[..14] + "@example.com";
        var c = await factory.CreateUserAsync(email);
        var me = await (await c.GetAsync("/api/auth/me")).JsonAsync();
        Assert.Equal(email, me.GetProperty("email").GetString());
        Assert.False(me.GetProperty("onboardingCompleted").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/auth/me")).StatusCode);

        var bad = await c.PostAsJsonAsync("/api/auth/login", new { email, password = "wrong999" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var ok = await c.PostAsJsonAsync("/api/auth/login", new { email, password = "abc12345" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Duplicate_email_and_weak_password_are_rejected_with_field_errors()
    {
        var email = $"dup{Guid.NewGuid():N}"[..12] + "@example.com";
        await factory.CreateUserAsync(email);
        var c = factory.CreateClient();
        var dup = await c.PostAsJsonAsync("/api/auth/register", new { email, password = "abc12345", displayName = "X" });
        Assert.Equal(HttpStatusCode.BadRequest, dup.StatusCode);
        Assert.Contains("email", await dup.Content.ReadAsStringAsync());

        var weak = await c.PostAsJsonAsync("/api/auth/register", new { email = "w" + email, password = "abcdefgh", displayName = "X" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Contains("password", await weak.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Delete_account_removes_access()
    {
        var email = $"del{Guid.NewGuid():N}"[..12] + "@example.com";
        var c = await factory.CreateUserAsync(email);
        var wrong = new HttpRequestMessage(HttpMethod.Delete, "/api/auth/account") { Content = JsonContent.Create(new { password = "nope1234" }) };
        Assert.Equal(HttpStatusCode.BadRequest, (await c.SendAsync(wrong)).StatusCode);

        var del = new HttpRequestMessage(HttpMethod.Delete, "/api/auth/account") { Content = JsonContent.Create(new { password = "abc12345" }) };
        Assert.Equal(HttpStatusCode.NoContent, (await c.SendAsync(del)).StatusCode);
        var relogin = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = "abc12345" });
        Assert.Equal(HttpStatusCode.BadRequest, relogin.StatusCode);
    }
}

[Collection("api")]
public class DataIsolationTests(ApiFactory factory)
{
    [Fact]
    public async Task A_user_cannot_read_or_modify_another_users_attempt()
    {
        var alice = await factory.CreateUserAsync();
        var bob = await factory.CreateUserAsync();

        var attempt = await (await alice.PostJsonAsync("/api/onboarding/placement/start")).JsonAsync();
        var id = attempt.GetProperty("id").GetString();

        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/tests/attempts/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PutJsonAsync($"/api/tests/attempts/{id}/answers", new { answers = Array.Empty<object>() })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PostJsonAsync($"/api/tests/attempts/{id}/submit")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await alice.GetAsync($"/api/tests/attempts/{id}")).StatusCode);
    }
}

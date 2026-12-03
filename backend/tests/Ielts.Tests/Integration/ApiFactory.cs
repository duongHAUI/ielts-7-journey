using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace Ielts.Tests.Integration;

/// <summary>
/// Boots the real API against a dedicated PostgreSQL database (recreated once per test run),
/// applying migrations and importing seed content exactly like production startup.
/// Connection: env IELTS_TEST_DB or the local default below.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("IELTS_TEST_DB")
        ?? "Host=localhost;Port=5432;Database=ielts_journey_test;Username=postgres;Password=postgres";

    public ApiFactory()
    {
        var csb = new NpgsqlConnectionStringBuilder(ConnectionString);
        var dbName = csb.Database!;
        csb.Database = "postgres";
        using var conn = new NpgsqlConnection(csb.ConnectionString);
        conn.Open();
        using (var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{dbName}\" WITH (FORCE)", conn)) drop.ExecuteNonQuery();
        using (var create = new NpgsqlCommand($"CREATE DATABASE \"{dbName}\"", conn)) create.ExecuteNonQuery();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("Content:Path", FindContentFolder());
        builder.UseSetting("RateLimits:AuthPerMinute", "10000");
        builder.UseSetting("Ai:RequestsPerHour", "10000");
        builder.UseSetting("Ai:AllowMock", "true");   // tests never call a real AI provider
        builder.UseSetting("Ai:Provider", "none");
        builder.UseSetting("Storage:LocalRoot", Path.Combine(Path.GetTempPath(), "ielts-test-storage"));
    }

    private static string FindContentFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "content", "roadmap")))
            dir = dir.Parent;
        return dir is null ? throw new DirectoryNotFoundException("content folder not found") : Path.Combine(dir.FullName, "content");
    }

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>A client with its own cookie container, already registered and signed in.</summary>
    public async Task<HttpClient> CreateUserAsync(string? email = null)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        email ??= $"u{Guid.NewGuid():N}"[..12] + "@example.com";
        var res = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "abc12345", displayName = "Tester" });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return client;
    }
}

[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<ApiFactory>;

public static class HttpExtensions
{
    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage res)
    {
        var text = await res.Content.ReadAsStringAsync();
        Assert.True(res.IsSuccessStatusCode, $"{(int)res.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement;
    }

    public static Task<HttpResponseMessage> PutJsonAsync(this HttpClient c, string url, object body) =>
        c.PutAsJsonAsync(url, body, ApiFactory.Json);

    public static Task<HttpResponseMessage> PostJsonAsync(this HttpClient c, string url, object? body = null) =>
        c.PostAsJsonAsync(url, body ?? new { }, ApiFactory.Json);
}

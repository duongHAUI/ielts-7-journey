using System.Text.Json;
using System.Text.Json.Nodes;

namespace Ielts.Application.Ai;

public record AiMessage(string Role, string Content);

/// <summary>Provider-agnostic request. <see cref="Schema"/> requests structured JSON output.</summary>
public record AiRequest(
    string Purpose,
    string System,
    IReadOnlyList<AiMessage> Messages,
    JsonObject? Schema = null,
    int MaxTokens = 8000,
    /// <summary>low | medium | high</summary>
    string Effort = "medium");

public record AiResult(string Text, string Provider, string Model, int InputTokens, int OutputTokens, bool IsDemo);

/// <summary>Text/JSON generation provider (Claude, mock). Implementations must never log prompts containing learner data.</summary>
public interface IAiTextClient
{
    /// <summary>True when a real provider is configured (false = mock or unavailable).</summary>
    bool IsRealProvider { get; }
    string ProviderName { get; }
    Task<AiResult> GenerateAsync(AiRequest request, CancellationToken ct);
}

public class AiOptions
{
    /// <summary>anthropic | mock. Empty = anthropic when a key exists, otherwise mock (if allowed).</summary>
    public string Provider { get; set; } = "";
    /// <summary>Allow the demo mock provider when no key is configured. Must be false in Production.</summary>
    public bool AllowMock { get; set; }
    public int TimeoutSeconds { get; set; } = 120;
    public int MaxRetries { get; set; } = 2;
    public int RequestsPerHour { get; set; } = 30;
    public AnthropicOptions Anthropic { get; set; } = new();
    public OpenAiOptions OpenAi { get; set; } = new();
    public AzureSpeechOptions AzureSpeech { get; set; } = new();
}

public class AnthropicOptions
{
    /// <summary>Read from configuration/environment (Ai__Anthropic__ApiKey or ANTHROPIC_API_KEY). Never stored in the database or sent to the browser.</summary>
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "claude-opus-5-5";
    /// <summary>Enable server-side refusal fallback (beta). Disable on platforms that do not support it.</summary>
    public bool ServerSideFallback { get; set; } = true;
}

public class OpenAiOptions
{
    public string? ApiKey { get; set; }
    public string RealtimeModel { get; set; } = "gpt-realtime";
    public string TranscribeModel { get; set; } = "gpt-4o-transcribe";
    public string TtsModel { get; set; } = "gpt-4o-mini-tts";
    public string TtsVoice { get; set; } = "alloy";
}

public class AzureSpeechOptions
{
    public string? Key { get; set; }
    public string? Region { get; set; }
}

public static class AiJson
{
    /// <summary>Extracts the first JSON object from model text (tolerates code fences / prose around it).</summary>
    public static JsonDocument? TryParseObject(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        try { return JsonDocument.Parse(text[start..(end + 1)]); }
        catch (JsonException) { return null; }
    }
}

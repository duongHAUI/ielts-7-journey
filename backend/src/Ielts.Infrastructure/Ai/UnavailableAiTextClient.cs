using Ielts.Application.Ai;
using Ielts.Application.Common;

namespace Ielts.Infrastructure.Ai;

/// <summary>Registered when no AI provider is configured. Services fall back to labelled demo logic (if allowed) or show a configuration message.</summary>
public class UnavailableAiTextClient : IAiTextClient
{
    public bool IsRealProvider => false;
    public string ProviderName => "none";
    public Task<AiResult> GenerateAsync(AiRequest request, CancellationToken ct) => throw new AiNotConfiguredException("AI");
}

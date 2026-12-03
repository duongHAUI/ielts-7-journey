using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Ielts.Application.Ai;
using Ielts.Application.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ielts.Infrastructure.Ai;

/// <summary>
/// Claude via the official Anthropic C# SDK. Structured JSON through output_config.format,
/// server-side refusal fallback (beta), SDK retries for 408/409/429/5xx, request timeout.
/// Learner text is never logged.
/// </summary>
public class AnthropicTextClient : IAiTextClient
{
    private readonly AnthropicClient _client;
    private readonly AiOptions _opt;
    private readonly ILogger<AnthropicTextClient> _log;

    public AnthropicTextClient(IOptions<AiOptions> options, ILogger<AnthropicTextClient> log)
    {
        _opt = options.Value;
        _log = log;
        _client = new AnthropicClient
        {
            ApiKey = _opt.Anthropic.ApiKey,
            MaxRetries = _opt.MaxRetries,
            Timeout = TimeSpan.FromSeconds(_opt.TimeoutSeconds),
        };
    }

    public bool IsRealProvider => true;
    public string ProviderName => "anthropic";

    public async Task<AiResult> GenerateAsync(AiRequest req, CancellationToken ct)
    {
        var p = new MessageCreateParams
        {
            Model = _opt.Anthropic.Model,
            MaxTokens = req.MaxTokens,
            System = req.System,
            Messages = req.Messages.Select(m => m.Role == "assistant"
                ? (BetaMessageParam)new BetaAssistantMessageParam { Content = m.Content }
                : new BetaUserMessageParam { Content = m.Content }).ToList(),
            OutputConfig = new BetaOutputConfig
            {
                Effort = req.Effort switch { "low" => Effort.Low, "high" => Effort.High, _ => Effort.Medium },
                Format = req.Schema is null ? null : new BetaJsonOutputFormat
                {
                    Schema = req.Schema.ToDictionary(kv => kv.Key, kv => JsonSerializer.SerializeToElement(kv.Value)),
                },
            },
        };
        if (_opt.Anthropic.ServerSideFallback)
        {
            p = p with { Betas = ["server-side-fallback-2026-07-01"], Fallbacks = new Default() };
        }

        try
        {
            var res = await _client.Beta.Messages.Create(p, ct);
            if (res.StopReason == "refusal")
                throw new AiProviderException("AI từ chối xử lý nội dung này. Vui lòng kiểm tra lại bài viết.");
            if (res.StopReason == "max_tokens")
                _log.LogWarning("AI response for {Purpose} hit max_tokens", req.Purpose);

            var text = string.Concat(res.Content.Select(b => b.Value).OfType<BetaTextBlock>().Select(t => t.Text));
            _log.LogInformation("AI {Purpose} model={Model} in={In} out={Out}", req.Purpose, res.Model, res.Usage.InputTokens, res.Usage.OutputTokens);
            return new AiResult(text, ProviderName, res.Model.ToString(), (int)res.Usage.InputTokens, (int)res.Usage.OutputTokens, false);
        }
        catch (AnthropicRateLimitException ex)
        {
            throw new AiProviderException("Dịch vụ AI đang quá tải. Vui lòng thử lại sau ít phút.", ex);
        }
        catch (AnthropicUnauthorizedException ex)
        {
            _log.LogError("Anthropic API key rejected (401). Check Ai:Anthropic:ApiKey.");
            throw new AiProviderException("Cấu hình AI không hợp lệ. Vui lòng liên hệ quản trị viên.", ex);
        }
        catch (AnthropicBadRequestException ex)
        {
            throw new AiProviderException("Yêu cầu gửi tới AI không hợp lệ.", ex);
        }
        catch (Anthropic5xxException ex)
        {
            throw new AiProviderException("Dịch vụ AI tạm thời gián đoạn. Vui lòng thử lại.", ex);
        }
        catch (AnthropicIOException ex)
        {
            throw new AiProviderException("Không kết nối được tới dịch vụ AI.", ex);
        }
        catch (AnthropicApiException ex)
        {
            throw new AiProviderException("Dịch vụ AI trả về lỗi.", ex);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new AiProviderException("AI phản hồi quá lâu (timeout). Vui lòng thử lại.", ex);
        }
    }
}

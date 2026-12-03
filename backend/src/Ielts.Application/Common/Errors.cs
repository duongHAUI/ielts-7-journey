namespace Ielts.Application.Common;

/// <summary>Domain/application errors translated to RFC 7807 problem responses by the API.</summary>
public abstract class AppException(string message, string code) : Exception(message)
{
    public string Code { get; } = code;
    public abstract int StatusCode { get; }
}

public sealed class NotFoundException(string message = "Không tìm thấy dữ liệu.")
    : AppException(message, "not_found")
{
    public override int StatusCode => 404;
}

public sealed class AppValidationException(string message, IDictionary<string, string[]>? errors = null)
    : AppException(message, "validation_error")
{
    public IDictionary<string, string[]> Errors { get; } = errors ?? new Dictionary<string, string[]>();
    public override int StatusCode => 400;
}

public sealed class ConflictException(string message) : AppException(message, "conflict")
{
    public override int StatusCode => 409;
}

public sealed class ForbiddenException(string message = "Bạn không có quyền truy cập dữ liệu này.")
    : AppException(message, "forbidden")
{
    public override int StatusCode => 403;
}

/// <summary>The AI feature needs a provider that is not configured.</summary>
public sealed class AiNotConfiguredException(string feature)
    : AppException($"Tính năng {feature} chưa được cấu hình AI provider. Vui lòng thêm API key ở backend (xem docs/AI_SETUP.md).", "ai_not_configured")
{
    public override int StatusCode => 503;
}

/// <summary>The AI provider failed (timeout, invalid output after retries, upstream error).</summary>
public sealed class AiProviderException(string message, Exception? inner = null)
    : AppException(message, "ai_provider_error")
{
    public Exception? Upstream { get; } = inner;
    public override int StatusCode => 502;
}

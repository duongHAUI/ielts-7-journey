using System.Security.Claims;
using Ielts.Application.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Ielts.Api.Infrastructure;

public static class RateLimitPolicies
{
    public const string Auth = "auth";
    public const string Ai = "ai";
}

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public bool IsAuthenticated => accessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    public Guid Id
    {
        get
        {
            var raw = accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(raw, out var id)
                ? id
                : throw new UnauthorizedAccessException("Not authenticated.");
        }
    }
}

/// <summary>Maps exceptions to RFC 7807 problem details. Never leaks stack traces or provider internals.</summary>
public sealed class AppExceptionHandler(ILogger<AppExceptionHandler> logger, IProblemDetailsService problems)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception ex, CancellationToken ct)
    {
        ProblemDetails pd;
        switch (ex)
        {
            case AppValidationException v:
                pd = new ValidationProblemDetails(v.Errors) { Title = v.Message, Status = 400 };
                pd.Extensions["code"] = v.Code;
                break;
            case AppException a:
                if (a is AiProviderException ai)
                    logger.LogWarning(ai.Upstream, "AI provider error: {Message}", ai.Message);
                pd = new ProblemDetails { Title = a.Message, Status = a.StatusCode };
                pd.Extensions["code"] = a.Code;
                break;
            case UnauthorizedAccessException:
                pd = new ProblemDetails { Title = "Phiên đăng nhập đã hết hạn.", Status = 401 };
                pd.Extensions["code"] = "unauthorized";
                break;
            case OperationCanceledException when http.RequestAborted.IsCancellationRequested:
                return true; // client went away
            default:
                logger.LogError(ex, "Unhandled exception on {Method} {Path}", http.Request.Method, http.Request.Path);
                pd = new ProblemDetails { Title = "Đã có lỗi xảy ra. Vui lòng thử lại.", Status = 500 };
                pd.Extensions["code"] = "server_error";
                break;
        }

        http.Response.StatusCode = pd.Status ?? 500;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = pd, Exception = ex });
    }
}

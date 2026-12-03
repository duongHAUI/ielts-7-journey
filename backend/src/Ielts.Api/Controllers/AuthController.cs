using System.ComponentModel.DataAnnotations;
using Ielts.Api.Infrastructure;
using Ielts.Application.Common;
using Ielts.Application.Users;
using Ielts.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Ielts.Api.Controllers;

public record RegisterRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    [Required, StringLength(80, MinimumLength = 1)] string DisplayName);

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password,
    bool RememberMe = true);

public record DeleteAccountRequest([Required] string Password);

public record SessionUserDto(Guid Id, string Email, string DisplayName, string OnboardingStep, bool OnboardingCompleted);

[ApiController]
[Route("api/auth")]
public class AuthController(
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    IProfileService profiles,
    ILogger<AuthController> logger) : ControllerBase
{
    /// <summary>Create an account and start a session.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult<SessionUserDto>> Register(RegisterRequest req, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = new AppUser { UserName = email, Email = email, DisplayName = req.DisplayName.Trim() };
        var result = await users.CreateAsync(user, req.Password);
        if (!result.Succeeded)
        {
            var errors = result.Errors
                .GroupBy(e => e.Code.StartsWith("Password") ? "password" : e.Code.Contains("Email") || e.Code.Contains("UserName") ? "email" : "general")
                .ToDictionary(g => g.Key, g => g.Select(TranslateIdentityError).Distinct().ToArray());
            throw new AppValidationException("Không thể tạo tài khoản.", errors);
        }

        await profiles.EnsureCreatedAsync(user.Id, ct);
        await signIn.SignInAsync(user, isPersistent: true);
        logger.LogInformation("User registered {UserId}", user.Id);
        return await SessionFor(user, ct);
    }

    /// <summary>Sign in with email and password.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult<SessionUserDto>> Login(LoginRequest req, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(req.Email.Trim().ToLowerInvariant());
        if (user is null)
            throw new AppValidationException("Email hoặc mật khẩu không đúng.");

        var result = await signIn.PasswordSignInAsync(user, req.Password, req.RememberMe, lockoutOnFailure: true);
        if (result.IsLockedOut)
            throw new AppValidationException("Tài khoản tạm khóa do đăng nhập sai nhiều lần. Vui lòng thử lại sau 10 phút.");
        if (!result.Succeeded)
            throw new AppValidationException("Email hoặc mật khẩu không đúng.");

        return await SessionFor(user, ct);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    /// <summary>Current session (401 when not signed in).</summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<SessionUserDto>> Me(CancellationToken ct)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        return await SessionFor(user, ct);
    }

    /// <summary>Permanently delete the account and all learning data (requires password).</summary>
    [HttpDelete("account")]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> DeleteAccount(DeleteAccountRequest req, [FromServices] IUserDataEraser eraser)
    {
        var user = await users.GetUserAsync(User) ?? throw new UnauthorizedAccessException();
        if (!await users.CheckPasswordAsync(user, req.Password))
            throw new AppValidationException("Mật khẩu không đúng.");

        // All user-owned rows cascade from AspNetUsers. Audio objects are removed by the storage cleanup.
        await eraser.EraseFilesAsync(user.Id);
        await users.DeleteAsync(user);
        await signIn.SignOutAsync();
        logger.LogInformation("User deleted account {UserId}", user.Id);
        return NoContent();
    }

    private async Task<SessionUserDto> SessionFor(AppUser user, CancellationToken ct)
    {
        var p = await profiles.GetForUserAsync(user.Id, ct);
        return new SessionUserDto(user.Id, user.Email ?? "", user.DisplayName, p.OnboardingStep, p.OnboardingCompleted);
    }

    private static string TranslateIdentityError(IdentityError e) => e.Code switch
    {
        "DuplicateUserName" or "DuplicateEmail" => "Email này đã được đăng ký.",
        "InvalidEmail" => "Email không hợp lệ.",
        "PasswordTooShort" => "Mật khẩu cần ít nhất 8 ký tự.",
        "PasswordRequiresDigit" => "Mật khẩu cần ít nhất 1 chữ số.",
        "PasswordRequiresLower" => "Mật khẩu cần ít nhất 1 chữ thường.",
        _ => e.Description,
    };
}

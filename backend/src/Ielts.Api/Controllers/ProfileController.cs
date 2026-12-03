using Ielts.Application.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ielts.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/profile")]
public class ProfileController(IProfileService profiles) : ControllerBase
{
    [HttpGet]
    public Task<ProfileDto> Get(CancellationToken ct) => profiles.GetAsync(ct);

    [HttpPut]
    public Task<ProfileDto> Update(UpdateProfileRequest req, CancellationToken ct) => profiles.UpdateAsync(req, ct);

    [HttpPut("preferences")]
    public Task<ProfileDto> UpdatePreferences(UpdatePreferencesRequest req, CancellationToken ct) =>
        profiles.UpdatePreferencesAsync(req, ct);
}

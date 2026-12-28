using System.Security.Claims;
using KidsOrganizationApp.Service.DTO;
using KidsOrganizationApp.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace KidsOrganizationApp.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AccountService service) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("login")]
    [ProducesResponseType(401)]
    [ProducesResponseType(429)]
    public async Task<ActionResult<SessionDTO>> Login(LoginRequest request, CancellationToken token)
    {
        var session = await service.LoginAsync(request, token);
        if (session is null)
            return Problem(statusCode: 401, title: "Неверный логин или пароль.");

        return Ok(session);
    }

    [HttpGet("me")]
    public Task<AccountDTO> Me(CancellationToken token) => service.GetAsync(UserId, token);

    [HttpPost("logout")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Logout(CancellationToken token)
    {
        await service.LogoutAsync(UserId, token);
        return NoContent();
    }

    [HttpPut("password")]
    [EnableRateLimiting("login")]
    [ProducesResponseType(429)]
    [ProducesResponseType(204)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken token)
    {
        await service.ChangePasswordAsync(UserId, request, token);
        return NoContent();
    }
}

using System.Security.Claims;
using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Repository;
using KidsOrganizationApp.Service.DTO;
using KidsOrganizationApp.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KidsOrganizationApp.Controllers;

[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api/users")]
public sealed class UsersController(AccountService service) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public Task<List<AccountDTO>> GetPage([FromQuery] PageQuery query, CancellationToken token) =>
        service.ListAsync(query.Offset, query.Limit, token);

    [HttpGet("{id:guid}")]
    public Task<AccountDTO> GetById(Guid id, CancellationToken token) => service.GetAsync(id, token);

    [HttpPost]
    [ProducesResponseType<AccountDTO>(201)]
    public async Task<ActionResult<AccountDTO>> Create(CreateAccountRequest request, CancellationToken token)
    {
        var user = await service.CreateAsync(request, token);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, user);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Update(Guid id, UpdateAccountRequest request, CancellationToken token)
    {
        await service.UpdateAsync(id, UserId, request, token);
        return NoContent();
    }

    [HttpPut("{id:guid}/password")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> ResetPassword(Guid id, ResetPasswordRequest request, CancellationToken token)
    {
        await service.ResetPasswordAsync(id, UserId, request.NewPassword, token);
        return NoContent();
    }
}

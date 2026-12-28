using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Repository;
using KidsOrganizationApp.Service.DTO;
using KidsOrganizationApp.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KidsOrganizationApp.Controllers;

[ApiController]
[Route("api/children")]
public sealed class ChildrenController(IChildService service) : ControllerBase
{
    [HttpGet]
    public Task<List<ChildDTO>> GetPage([FromQuery] PersonQuery query, CancellationToken token) =>
        service.GetPageAsync(query, token);

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ChildDTO> GetById(Guid id, CancellationToken cancellationToken) =>
        service.GetChildByIdAsync(id, cancellationToken);

    [Authorize(Roles = Roles.Writers)]
    [HttpPost]
    [ProducesResponseType<ChildDTO>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ChildDTO>> Create(ChildRequest request, CancellationToken cancellationToken)
    {
        var created = await service.AddChildAsync(request.ToDto(), cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [Authorize(Roles = Roles.Writers)]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, ChildRequest request, CancellationToken cancellationToken)
    {
        await service.UpdateChildAsync(request.ToDto(id), cancellationToken);
        return NoContent();
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await service.DeleteChildAsync(id, cancellationToken);
        return NoContent();
    }
}

using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Repository;
using KidsOrganizationApp.Service.DTO;
using KidsOrganizationApp.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KidsOrganizationApp.Controllers;

[ApiController]
[Route("api/parents")]
public sealed class ParentsController(IParentService service) : ControllerBase
{
    [HttpGet]
    public Task<List<ParentDTO>> GetPage([FromQuery] PersonQuery query, CancellationToken token) =>
        service.GetPageAsync(query, token);

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ParentDTO> GetById(Guid id, CancellationToken cancellationToken) =>
        service.GetParentByIdAsync(id, cancellationToken);

    [Authorize(Roles = Roles.Writers)]
    [HttpPost]
    [ProducesResponseType<ParentDTO>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ParentDTO>> Create(ParentRequest request, CancellationToken cancellationToken)
    {
        var created = await service.AddAsync(request.ToDto(), cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [Authorize(Roles = Roles.Writers)]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, ParentRequest request, CancellationToken cancellationToken)
    {
        await service.UpdateAsync(request.ToDto(id), cancellationToken);
        return NoContent();
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}

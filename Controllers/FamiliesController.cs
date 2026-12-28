using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Repository;
using KidsOrganizationApp.Service.DTO;
using KidsOrganizationApp.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KidsOrganizationApp.Controllers;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class FamilyRequest
{
    [Required]
    public required ChildRequest Child { get; init; }

    [Required, MinLength(1), MaxLength(2)]
    public required List<ParentRequest> Parents { get; init; }
}

[ApiController]
[Route("api")]
public sealed class FamiliesController(FamilyService service) : ControllerBase
{
    [Authorize(Roles = Roles.Writers)]
    [HttpPost("families")]
    [ProducesResponseType<ChildDTO>(201)]
    public async Task<ActionResult<ChildDTO>> Create(FamilyRequest request, CancellationToken token)
    {
        if (request.Parents.Any(p => p is null))
            return Problem(statusCode: 400, title: "Укажите данные каждого родителя.");

        var parents = request.Parents.Select(p => p.ToDto()).ToList();
        var child = await service.CreateAsync(request.Child.ToDto(), parents, token);
        return CreatedAtAction(nameof(ChildrenController.GetById), "Children", new { id = child.Id }, child);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("families/{childId:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Delete(Guid childId, CancellationToken token)
    {
        await service.DeleteAsync(childId, token);
        return NoContent();
    }

    [HttpGet("children/{id:guid}/parents")]
    public Task<List<ParentDTO>> GetParents(Guid id, CancellationToken token) => service.GetParentsAsync(id, token);

    [HttpGet("parents/{id:guid}/children")]
    public Task<List<ChildDTO>> GetChildren(Guid id, [FromQuery] PageQuery query, CancellationToken token) =>
        service.GetChildrenAsync(id, query, token);

    [Authorize(Roles = Roles.Writers)]
    [HttpPut("children/{id:guid}/parents/{parentId:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Link(Guid id, Guid parentId, CancellationToken token)
    {
        await service.LinkAsync(id, parentId, token);
        return NoContent();
    }

    [Authorize(Roles = Roles.Writers)]
    [HttpDelete("children/{id:guid}/parents/{parentId:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Unlink(Guid id, Guid parentId, CancellationToken token)
    {
        await service.UnlinkAsync(id, parentId, token);
        return NoContent();
    }
}

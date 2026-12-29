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
public sealed class EventRequest
{
    [Required, MaxLength(100)]
    public required string Name { get; init; }
    [Required]
    public required DateTime Date { get; init; }
}

[ApiController]
[Route("api/events")]
public sealed class EventsController(IEventService service) : ControllerBase
{
    [HttpGet]
    public Task<List<EventDTO>> GetPage([FromQuery] EventQuery query, CancellationToken token) =>
        service.GetPageAsync(query, token);

    [HttpGet("{id:guid}")]
    public Task<EventDTO> GetById(Guid id, CancellationToken token) => service.GetByIdAsync(id, token);

    [Authorize(Roles = Roles.Writers)]
    [HttpPost]
    [ProducesResponseType<EventDTO>(201)]
    public async Task<ActionResult<EventDTO>> Create(EventRequest request, CancellationToken token)
    {
        var created = await service.AddAsync(new EventDTO(Guid.Empty, request.Name, request.Date), token);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [Authorize(Roles = Roles.Writers)]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Update(Guid id, EventRequest request, CancellationToken token)
    {
        await service.UpdateAsync(new EventDTO(id, request.Name, request.Date), token);
        return NoContent();
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await service.DeleteAsync(id, token);
        return NoContent();
    }
}

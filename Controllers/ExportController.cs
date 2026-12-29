using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KidsOrganizationApp.Controllers;

[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api/export")]
public sealed class ExportController(ExportService service) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(FileStreamResult), 200, "application/zip")]
    public async Task<IActionResult> Download(CancellationToken token)
    {
        var stream = await service.CreateArchiveAsync(token);
        return File(stream, "application/zip", $"kids-{DateTime.UtcNow:yyyyMMdd}.zip");
    }
}

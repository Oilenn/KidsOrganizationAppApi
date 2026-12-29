using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Repository;
using KidsOrganizationApp.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using DocumentType = KidsOrganizationApp.Domain.Document.DocumentType;

namespace KidsOrganizationApp.Controllers;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DocumentRequest
{
    [Required, Range(1, 5)]
    public DocumentType Type { get; init; }
}

public sealed class UploadRequest : DocumentRequest
{
    [Required]
    public required IFormFile File { get; init; }
}

public sealed class ReplaceContentRequest
{
    [Required]
    public required IFormFile File { get; init; }
}

[ApiController]
[Authorize(Roles = Roles.Writers)]
[Route("api")]
public sealed class DocumentsController(DocumentService service) : ControllerBase
{
    [HttpGet("documents")]
    public Task<List<DocumentInfo>> GetPage([FromQuery] DocumentQuery query, CancellationToken token) =>
        service.GetPageAsync(query, token);

    [HttpGet("children/{id:guid}/documents")]
    public Task<List<DocumentInfo>> GetChildDocuments(Guid id, [FromQuery] PageQuery query, CancellationToken token) =>
        service.ListAsync(DocumentOwnerType.Child, id, query, token);

    [HttpPost("children/{id:guid}/documents")]
    [RequestSizeLimit(DocumentService.MaxBytes + 65536)]
    [ProducesResponseType<DocumentInfo>(201)]
    public Task<ActionResult<DocumentInfo>> UploadChildDocument(
        Guid id, [FromForm] UploadRequest request, CancellationToken token) =>
        UploadAsync(DocumentOwnerType.Child, id, request, token);

    [HttpGet("parents/{id:guid}/documents")]
    public Task<List<DocumentInfo>> GetParentDocuments(Guid id, [FromQuery] PageQuery query, CancellationToken token) =>
        service.ListAsync(DocumentOwnerType.Parent, id, query, token);

    [HttpPost("parents/{id:guid}/documents")]
    [RequestSizeLimit(DocumentService.MaxBytes + 65536)]
    [ProducesResponseType<DocumentInfo>(201)]
    public Task<ActionResult<DocumentInfo>> UploadParentDocument(
        Guid id, [FromForm] UploadRequest request, CancellationToken token) =>
        UploadAsync(DocumentOwnerType.Parent, id, request, token);

    [HttpGet("events/{id:guid}/documents")]
    public Task<List<DocumentInfo>> GetEventDocuments(Guid id, [FromQuery] PageQuery query, CancellationToken token) =>
        service.ListAsync(DocumentOwnerType.Event, id, query, token);

    [HttpPost("events/{id:guid}/documents")]
    [RequestSizeLimit(DocumentService.MaxBytes + 65536)]
    [ProducesResponseType<DocumentInfo>(201)]
    public Task<ActionResult<DocumentInfo>> UploadEventDocument(
        Guid id, [FromForm] UploadRequest request, CancellationToken token) =>
        UploadAsync(DocumentOwnerType.Event, id, request, token);

    [HttpGet("documents/{id:guid}")]
    public Task<DocumentInfo> GetById(Guid id, CancellationToken token) => service.GetAsync(id, token);

    [HttpGet("documents/{id:guid}/content")]
    [ProducesResponseType(typeof(FileContentResult), 200, "application/pdf", "image/png", "image/jpeg")]
    public async Task<IActionResult> Download(Guid id, CancellationToken token)
    {
        var file = await service.DownloadAsync(id, token);
        var extension = DocumentService.Extension(file.ContentType);

        return File(file.Data, file.ContentType, $"{id}.{extension}");
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("documents/{id:guid}/content")]
    [RequestSizeLimit(DocumentService.MaxBytes + 65536)]
    [ProducesResponseType(204)]
    public async Task<IActionResult> ReplaceContent(Guid id, [FromForm] ReplaceContentRequest request, CancellationToken token)
    {
        if (Request.Form.Files.Count != 1 || Request.Form.Count != 0)
            return Problem(statusCode: 400, title: "Передайте один файл в поле file.");

        await using var stream = request.File.OpenReadStream();
        await service.ReplaceContentAsync(id, stream, request.File.Length, token);
        return NoContent();
    }

    [HttpPut("documents/{id:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Update(Guid id, DocumentRequest request, CancellationToken token)
    {
        await service.UpdateAsync(id, request.Type, token);
        return NoContent();
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("documents/{id:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await service.DeleteAsync(id, token);
        return NoContent();
    }

    private async Task<ActionResult<DocumentInfo>> UploadAsync(
        DocumentOwnerType owner, Guid id, UploadRequest request, CancellationToken token)
    {
        if (Request.Form.Files.Count != 1 || Request.Form.Count != 1 || Request.Form["type"].Count != 1)
            return Problem(statusCode: 400, title: "Передайте только поля type и file.");

        await using var stream = request.File.OpenReadStream();
        var document = await service.UploadAsync(owner, id, request.Type, stream, request.File.Length, token);
        return CreatedAtAction(nameof(GetById), new { id = document.Id }, document);
    }
}

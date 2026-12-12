using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.API.Filters;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers;

/// <summary>Documents on purchase requests, supplier invoices, goods receipts and payments. Reaching one needs the permission AND access to the record it belongs to.</summary>
[Route("api/v1/attachments")]
public class AttachmentsController : ApiControllerBase
{
    private readonly IAttachmentService _attachments;
    /// <summary>Creates the controller with the services it uses.</summary>
    public AttachmentsController(IAttachmentService attachments) => _attachments = attachments;

    /// <summary>Lists the files attached to a document (entity type and id in the query string).</summary>
    /// <remarks>Route: <c>GET /api/v1/attachments</c>. Requires permission <c>Attachment.View</c>.</remarks>
    [HasPermission("Attachment.View")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AttachmentDto>>> List([FromQuery] string entityType, [FromQuery] int entityId, CancellationToken ct)
        => Respond(await _attachments.ListAsync(entityType, entityId, ct));

    /// <summary>multipart/form-data with entityType, entityId and file (at most 5 MB).</summary>
    [HasPermission("Attachment.Add")]
    [SkipAudit]   // the file must not be serialised into the audit log; the new Attachment row is audited by the data layer
    [RequestSizeLimit(AttachmentService.MaxBytes + 512 * 1024)]
    [HttpPost]
    public async Task<ActionResult<AttachmentDto>> Upload([FromForm] string entityType, [FromForm] int entityId, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return ToError("VALIDATION", "Choose a file to upload.");
        if (file.Length > AttachmentService.MaxBytes) return ToError("VALIDATION", $"The file is larger than {AttachmentService.MaxBytes / (1024 * 1024)} MB.");
        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream((int)file.Length);
        await stream.CopyToAsync(buffer, ct);
        var result = await _attachments.UploadAsync(entityType, entityId, file.FileName, buffer.ToArray(), ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToError(result.ErrorCode!, result.Error!);
    }

    /// <summary>Downloads the content of an attachment.</summary>
    /// <remarks>Route: <c>GET /api/v1/attachments/{id:int}/download</c>. Requires permission <c>Attachment.View</c>.</remarks>
    [HasPermission("Attachment.View")]
    [HttpGet("{id:int}/download")]
    public async Task<IActionResult> Download(int id, CancellationToken ct)
    {
        var result = await _attachments.DownloadAsync(id, ct);
        if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);
        // always a download, never rendered by the browser, whatever the file claims to be
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(result.Value!.Content, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>Deletes an attachment.</summary>
    /// <remarks>Route: <c>DELETE /api/v1/attachments/{id:int}</c>. Requires permission <c>Attachment.Add</c>.</remarks>
    [HasPermission("Attachment.Add")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var result = await _attachments.DeleteAsync(id, ct);
        return result.IsSuccess ? NoContent() : ToError(result.ErrorCode!, result.Error!);
    }
}

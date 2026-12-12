using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

/// <summary>Stores and serves files attached to business documents. Access follows the access to the document the file belongs to.</summary>
public interface IAttachmentService
{
    /// <summary>
    /// Lists the files attached to a document.
    /// </summary>
    /// <returns>The file descriptions (without the content).</returns>
    Task<GenericResult<IReadOnlyList<AttachmentDto>>> ListAsync(string entityType, int entityId, CancellationToken ct = default);
    /// <summary>
    /// Attaches a file to a document after checking its size and type.
    /// </summary>
    /// <returns>The stored file description or a failure.</returns>
    Task<GenericResult<AttachmentDto>> UploadAsync(string entityType, int entityId, string fileName, byte[] content, CancellationToken ct = default);
    /// <summary>
    /// Gets the content of an attachment.
    /// </summary>
    /// <returns>The file name, type and bytes, or a failure.</returns>
    Task<GenericResult<AttachmentFile>> DownloadAsync(int id, CancellationToken ct = default);
    /// <summary>
    /// Deletes an attachment.
    /// </summary>
    /// <returns>Success or a failure.</returns>
    Task<Result> DeleteAsync(int id, CancellationToken ct = default);
}

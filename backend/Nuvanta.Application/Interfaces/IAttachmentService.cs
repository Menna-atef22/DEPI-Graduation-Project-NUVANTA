using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

public interface IAttachmentService
{
    Task<GenericResult<IReadOnlyList<AttachmentDto>>> ListAsync(string entityType, int entityId, CancellationToken ct = default);
    Task<GenericResult<AttachmentDto>> UploadAsync(string entityType, int entityId, string fileName, byte[] content, CancellationToken ct = default);
    Task<GenericResult<AttachmentFile>> DownloadAsync(int id, CancellationToken ct = default);
    Task<Result> DeleteAsync(int id, CancellationToken ct = default);
}

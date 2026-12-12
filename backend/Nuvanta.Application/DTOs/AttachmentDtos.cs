namespace Nuvanta.Application.DTOs;

/// <summary>The description of a stored file (name, type, size and uploader) without its content.</summary>
public sealed record AttachmentDto(
    int AttachmentID, string EntityType, int EntityID, string FileName, string ContentType, int SizeBytes,
    int UploadedBy, string? UploadedByName, DateTime UploadedAt);

/// <summary>A document ready to be sent back to the browser.</summary>
public sealed record AttachmentFile(string FileName, string ContentType, byte[] Content);

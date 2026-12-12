namespace TechWise.Application.Evidence;

/// <summary>
/// Uploaded evidence. <see cref="FileName"/> is kept as display metadata only: it is never used to
/// build a storage path.
/// </summary>
public sealed record EvidenceUpload(string FileName, string? DeclaredContentType, long SizeBytes, Stream Content);

public sealed record StoredEvidenceFile(
    string StorageReference,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    long OriginalSizeBytes);

public sealed record EvidenceSaveResult(StoredEvidenceFile? File, string? ErrorCode, string? Message);

public sealed record EvidenceFileContent(Stream Content, string ContentType, string FileName, long SizeBytes);

/// <summary>
/// Provider-neutral evidence storage. The implementation validates the content itself instead of
/// trusting the declared media type, generates the stored name, and never accepts a client path.
/// A production deployment can replace the local implementation with object storage without changing
/// the marketplace service.
/// </summary>
public interface IEvidenceStorage
{
    Task<EvidenceSaveResult> SaveAsync(EvidenceUpload upload, CancellationToken cancellationToken = default);

    Task<EvidenceFileContent?> OpenReadAsync(string storageReference, CancellationToken cancellationToken = default);
}

public static class EvidenceStorageErrorCodes
{
    public const string Empty = "empty_file";
    public const string TooLarge = "file_too_large";
    public const string UnsupportedType = "unsupported_file_type";
    public const string InvalidName = "invalid_file_name";
    public const string NotFound = "stored_file_not_found";
}

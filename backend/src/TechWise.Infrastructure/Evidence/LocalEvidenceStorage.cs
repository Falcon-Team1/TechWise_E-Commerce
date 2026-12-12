using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using TechWise.Application.Evidence;

namespace TechWise.Infrastructure.Evidence;

public sealed class EvidenceStorageOptions
{
    /// <summary>Root directory for locally stored evidence. Never served directly over HTTP.</summary>
    public string StorageRoot { get; set; } = Path.Combine(AppContext.BaseDirectory, "evidence-store");

    /// <summary>Maximum accepted file size. The default is 5 MiB.</summary>
    public long MaxBytes { get; set; } = 5 * 1024 * 1024;
}

/// <summary>
/// Development-safe local evidence storage.
/// <para>
/// The stored file name is generated (<c>local://yyyy/MM/{guid}.{ext}</c>), so a client-supplied name
/// can never escape the storage root. The media type is detected from the file signature, not from
/// the declared content type, and only PDF, PNG, and JPEG are accepted. The hash is recorded so a
/// later change to the bytes is detectable. This is not production object storage: durability,
/// replication, virus scanning, and lifecycle policies are the deployment provider's responsibility.
/// </para>
/// </summary>
public sealed class LocalEvidenceStorage(IOptions<EvidenceStorageOptions> options) : IEvidenceStorage
{
    private readonly EvidenceStorageOptions settings = options.Value;

    private static readonly (string ContentType, string Extension, byte[] Signature)[] AllowedSignatures =
    [
        ("application/pdf", ".pdf", [0x25, 0x50, 0x44, 0x46]),            // %PDF
        ("image/png", ".png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
        ("image/jpeg", ".jpg", [0xFF, 0xD8, 0xFF])
    ];

    public async Task<EvidenceSaveResult> SaveAsync(EvidenceUpload upload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(upload);

        var safeName = SanitiseFileName(upload.FileName);

        if (safeName is null)
        {
            return new EvidenceSaveResult(null, EvidenceStorageErrorCodes.InvalidName,
                "A file name of letters, digits, spaces, dots, dashes, or underscores is required (maximum 120 characters).");
        }

        if (upload.SizeBytes <= 0)
        {
            return new EvidenceSaveResult(null, EvidenceStorageErrorCodes.Empty, "The uploaded file is empty.");
        }

        if (upload.SizeBytes > settings.MaxBytes)
        {
            return new EvidenceSaveResult(null, EvidenceStorageErrorCodes.TooLarge,
                $"The uploaded file exceeds the {settings.MaxBytes} byte limit.");
        }

        // Read a bounded prefix first so the signature check does not depend on the client's claim.
        var header = new byte[16];
        var headerLength = await upload.Content.ReadAsync(header.AsMemory(0, header.Length), cancellationToken)
            .ConfigureAwait(false);

        var signature = AllowedSignatures.FirstOrDefault(candidate => Matches(header, headerLength, candidate.Signature));

        if (signature.ContentType is null)
        {
            return new EvidenceSaveResult(null, EvidenceStorageErrorCodes.UnsupportedType,
                "Only PDF, PNG, and JPEG evidence is accepted; the file content does not match an allowed type.");
        }

        var now = DateTimeOffset.UtcNow;
        var relativeDirectory = Path.Combine(now.ToString("yyyy"), now.ToString("MM"));
        var storedName = $"{Guid.CreateVersion7():N}{signature.Extension}";
        var root = Path.GetFullPath(settings.StorageRoot);
        var directory = Path.GetFullPath(Path.Combine(root, relativeDirectory));

        if (!directory.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            return new EvidenceSaveResult(null, EvidenceStorageErrorCodes.InvalidName, "The storage path is not valid.");
        }

        Directory.CreateDirectory(directory);

        var fullPath = Path.Combine(directory, storedName);
        long total = 0;

        await using (var target = File.Create(fullPath))
        using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        {
            // The signature bytes are part of the file, so they are written to the hash and the file.
            await target.WriteAsync(header.AsMemory(0, headerLength), cancellationToken).ConfigureAwait(false);
            hash.AppendData(header, 0, headerLength);
            total = headerLength;

            var buffer = new byte[81920];
            int read;

            while ((read = await upload.Content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                total += read;

                if (total > settings.MaxBytes)
                {
                    await target.DisposeAsync().ConfigureAwait(false);
                    File.Delete(fullPath);
                    return new EvidenceSaveResult(null, EvidenceStorageErrorCodes.TooLarge,
                        $"The uploaded file exceeds the {settings.MaxBytes} byte limit.");
                }

                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                hash.AppendData(buffer, 0, read);
            }

            var digest = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();

            return new EvidenceSaveResult(
                new StoredEvidenceFile(
                    StorageReference: $"local://{relativeDirectory.Replace('\\', '/')}/{storedName}",
                    FileName: safeName,
                    ContentType: signature.ContentType,
                    SizeBytes: total,
                    Sha256: digest,
                    OriginalSizeBytes: total),
                null,
                null);
        }
    }

    public Task<EvidenceFileContent?> OpenReadAsync(string storageReference, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storageReference)
            || !storageReference.StartsWith("local://", StringComparison.Ordinal))
        {
            return Task.FromResult<EvidenceFileContent?>(null);
        }

        var root = Path.GetFullPath(settings.StorageRoot);
        var relative = storageReference["local://".Length..].Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(root, relative));

        // Refuse anything that resolves outside the configured root (defence in depth: the reference is
        // generated by this class, but stored metadata is still untrusted input).
        if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
        {
            return Task.FromResult<EvidenceFileContent?>(null);
        }

        var extension = Path.GetExtension(fullPath);
        var contentType = AllowedSignatures.FirstOrDefault(item => item.Extension == extension).ContentType
                          ?? "application/octet-stream";

        var stream = File.OpenRead(fullPath);

        return Task.FromResult<EvidenceFileContent?>(
            new EvidenceFileContent(stream, contentType, Path.GetFileName(fullPath), stream.Length));
    }

    private static bool Matches(byte[] header, int length, byte[] signature) =>
        length >= signature.Length && header.AsSpan(0, signature.Length).SequenceEqual(signature);

    private static string? SanitiseFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        // Take the final path segment on both separators so a client path cannot be stored.
        var lastSegment = fileName.Split('/', '\\').Last().Trim();

        var builder = new StringBuilder(lastSegment.Length);

        foreach (var character in lastSegment)
        {
            if (char.IsLetterOrDigit(character) || character is ' ' or '.' or '-' or '_')
            {
                builder.Append(character);
            }
        }

        var cleaned = builder.ToString().Trim().Trim('.');

        if (cleaned.Length is 0 or > 120)
        {
            return null;
        }

        return cleaned;
    }
}

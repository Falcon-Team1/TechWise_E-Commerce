using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechWise.Application.Evidence;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Evidence;

/// <summary>
/// Local demo evidence storage that keeps the bytes in SQL Server (<c>varbinary(max)</c>) instead of
/// the filesystem. Metadata stays on <see cref="EvidenceItem"/> so listing queries never load
/// binaries. Photographs are decoded and re-encoded by <see cref="EvidenceImageProcessor"/> before
/// they are written, which drops EXIF/GPS metadata and bounds the stored size. PDFs are stored as
/// received because re-encoding a document would change it.
/// <para>
/// References written by the previous filesystem adapter (<c>local://</c>) remain readable through a
/// fallback, so an existing upload does not become unreadable.
/// </para>
/// </summary>
public sealed class DatabaseEvidenceStorage(
    TechWiseDbContext context,
    IOptions<EvidenceStorageOptions> options,
    LocalEvidenceStorage legacy) : IEvidenceStorage
{
    private readonly EvidenceStorageOptions settings = options.Value;

    private static readonly (string ContentType, string Extension, byte[] Signature)[] AllowedSignatures =
    [
        ("application/pdf", ".pdf", [0x25, 0x50, 0x44, 0x46]),
        ("image/png", ".png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
        ("image/jpeg", ".jpg", [0xFF, 0xD8, 0xFF])
    ];

    public async Task<EvidenceSaveResult> SaveAsync(
        EvidenceUpload upload,
        CancellationToken cancellationToken = default)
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

        var original = await ReadBoundedAsync(upload.Content, settings.MaxBytes, cancellationToken)
            .ConfigureAwait(false);

        if (original is null)
        {
            return new EvidenceSaveResult(null, EvidenceStorageErrorCodes.TooLarge,
                $"The uploaded file exceeds the {settings.MaxBytes} byte limit.");
        }

        var signature = AllowedSignatures.FirstOrDefault(candidate => Matches(original, candidate.Signature));

        if (signature.ContentType is null)
        {
            return new EvidenceSaveResult(null, EvidenceStorageErrorCodes.UnsupportedType,
                "Only PDF, PNG, and JPEG evidence is accepted; the file content does not match an allowed type.");
        }

        byte[] stored;
        string storedContentType;

        if (signature.ContentType == "application/pdf")
        {
            stored = original;
            storedContentType = signature.ContentType;
        }
        else
        {
            if (!EvidenceImageProcessor.TryProcess(original, out var processed, out var error) || processed is null)
            {
                return new EvidenceSaveResult(null, EvidenceStorageErrorCodes.UnsupportedType,
                    error ?? "The image could not be processed.");
            }

            stored = processed.Content;
            storedContentType = "image/jpeg";
        }

        if (stored.LongLength > settings.MaxBytes)
        {
            return new EvidenceSaveResult(null, EvidenceStorageErrorCodes.TooLarge,
                $"The re-encoded file still exceeds the {settings.MaxBytes} byte limit.");
        }

        var now = DateTimeOffset.UtcNow;
        var id = Guid.CreateVersion7();
        var reference = $"db://evidence/{id:N}";
        var digest = Convert.ToHexString(SHA256.HashData(stored)).ToLowerInvariant();

        context.EvidenceBlobs.Add(new EvidenceBlob
        {
            EvidenceBlobId = id,
            StorageReference = reference,
            FileName = safeName,
            ContentType = storedContentType,
            OriginalSizeBytes = original.LongLength,
            SizeBytes = stored.LongLength,
            Sha256 = digest,
            Content = stored,
            CreatedAt = now
        });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new EvidenceSaveResult(
            new StoredEvidenceFile(reference, safeName, storedContentType, stored.LongLength, digest, original.LongLength),
            null,
            null);
    }

    public async Task<EvidenceFileContent?> OpenReadAsync(
        string storageReference,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storageReference))
        {
            return null;
        }

        // Existing filesystem uploads stay readable after the switch to database bytes.
        if (storageReference.StartsWith("local://", StringComparison.Ordinal))
        {
            return await legacy.OpenReadAsync(storageReference, cancellationToken).ConfigureAwait(false);
        }

        const string prefix = "db://evidence/";

        if (!storageReference.StartsWith(prefix, StringComparison.Ordinal)
            || !Guid.TryParse(storageReference[prefix.Length..], out var id))
        {
            return null;
        }

        var blob = await context.EvidenceBlobs
            .AsNoTracking()
            .Where(candidate => candidate.EvidenceBlobId == id)
            .Select(candidate => new
            {
                candidate.Content,
                candidate.ContentType,
                candidate.FileName,
                candidate.SizeBytes
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (blob is null)
        {
            return null;
        }

        return new EvidenceFileContent(
            new MemoryStream(blob.Content, writable: false),
            blob.ContentType,
            blob.FileName,
            blob.SizeBytes);
    }

    private static async Task<byte[]?> ReadBoundedAsync(
        Stream source,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        long total = 0;
        int read;

        while ((read = await source.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            total += read;

            if (total > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static bool Matches(byte[] header, byte[] signature) =>
        header.Length >= signature.Length && header.AsSpan(0, signature.Length).SequenceEqual(signature);

    private static string? SanitiseFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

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

        return cleaned.Length is 0 or > 120 ? null : cleaned;
    }
}

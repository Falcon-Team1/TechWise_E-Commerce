namespace TechWise.Application.ProductTruth;

/// <summary>Input for an authorised fact or compatibility-source ingestion.</summary>
public sealed record IngestFactRequest(
    string FactName,
    string? AttributeCode,
    string? TextValue,
    decimal? NumericValue,
    bool? BooleanValue,
    string? UnitCode,
    string ProducerTypeCode,
    string VerificationStatusCode,
    string ConfidenceLevelCode,
    ProductSourceInput Source,
    Guid? EvidenceSubmissionId);

public sealed record ProductSourceInput(
    string SourceTypeCode,
    string SourceReference,
    string? PublisherName,
    string? Url);

public sealed record IngestFactResult(Guid ProductFactId, bool Created);

public sealed record RecordConflictRequest(Guid OtherProductFactId, string Description);

public sealed record RecordedConflictResult(Guid InformationConflictId);

public static class ProductTruthErrorCodes
{
    public const string ProductNotFound = "product_not_found";
    public const string FactNotFound = "fact_not_found";
    public const string InvalidFact = "invalid_fact";
    public const string InvalidVocabulary = "invalid_vocabulary";
    public const string SourceMismatch = "source_mismatch";
    public const string EvidenceMismatch = "evidence_mismatch";
    public const string ConflictExists = "conflict_exists";
}

/// <summary>Write-result envelope. Writes never return mutable domain entities to the client.</summary>
public sealed record TruthWriteResult<T>(T? Value, string? ErrorCode, string? Message)
{
    public bool Success => ErrorCode is null;

    public static TruthWriteResult<T> Ok(T value) => new(value, null, null);

    public static TruthWriteResult<T> Fail(string code, string message) => new(default, code, message);
}

public interface IProductTruthService
{
    Task<TruthWriteResult<IngestFactResult>> IngestFactAsync(
        Guid productId,
        IngestFactRequest request,
        Guid actorId,
        CancellationToken cancellationToken = default);

    Task<TruthWriteResult<RecordedConflictResult>> RecordConflictAsync(
        Guid productId,
        Guid productFactId,
        RecordConflictRequest request,
        Guid actorId,
        CancellationToken cancellationToken = default);
}

using Microsoft.EntityFrameworkCore;
using TechWise.Application.Abstractions.Audit;
using TechWise.Application.ProductTruth;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.ProductTruth;

/// <summary>
/// Authoritative product-truth writes. Facts, provenance, evidence links, and conflicts are stored
/// only through this service; AI output never enters the database without the same validation and
/// is never treated as verified product truth.
/// </summary>
public sealed class ProductTruthService(
    TechWiseDbContext context,
    IAuditRecorder auditRecorder,
    TimeProvider timeProvider) : IProductTruthService
{
    private static readonly string[] VerifiedProducerTypes =
    [
        ProducerTypeCodes.Manufacturer,
        ProducerTypeCodes.Laboratory,
        ProducerTypeCodes.Telemetry
    ];

    public async Task<TruthWriteResult<IngestFactResult>> IngestFactAsync(
        Guid productId,
        IngestFactRequest request,
        Guid actorId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var product = await context.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ProductId == productId, cancellationToken)
            .ConfigureAwait(false);

        if (product is null)
        {
            return TruthWriteResult<IngestFactResult>.Fail(
                ProductTruthErrorCodes.ProductNotFound, "The product does not exist.");
        }

        if (request.Source is null
            || string.IsNullOrWhiteSpace(request.FactName)
            || string.IsNullOrWhiteSpace(request.Source.SourceReference)
            || string.IsNullOrWhiteSpace(request.Source.SourceTypeCode))
        {
            return TruthWriteResult<IngestFactResult>.Fail(
                ProductTruthErrorCodes.InvalidFact, "A fact name and a source reference and type are required.");
        }

        var values = new object?[] { request.TextValue, request.NumericValue, request.BooleanValue };

        if (values.Count(value => value is not null) != 1)
        {
            return TruthWriteResult<IngestFactResult>.Fail(
                ProductTruthErrorCodes.InvalidFact, "Provide exactly one of textValue, numericValue, or booleanValue.");
        }

        if (!ProducerTypeCodes.All.Contains(request.ProducerTypeCode)
            || !VerificationStatusCodes.All.Contains(request.VerificationStatusCode)
            || !ConfidenceLevelCodes.All.Contains(request.ConfidenceLevelCode)
            || !ProductSourceTypeCodes.All.Contains(request.Source.SourceTypeCode))
        {
            return TruthWriteResult<IngestFactResult>.Fail(
                ProductTruthErrorCodes.InvalidVocabulary, "One or more vocabulary codes are not recognised.");
        }

        if (string.Equals(request.ProducerTypeCode, ProducerTypeCodes.AiGenerated, StringComparison.Ordinal)
            && !string.Equals(request.VerificationStatusCode, VerificationStatusCodes.Unverified, StringComparison.Ordinal))
        {
            return TruthWriteResult<IngestFactResult>.Fail(
                ProductTruthErrorCodes.InvalidVocabulary,
                "AI-produced text cannot be recorded as a verified fact.");
        }

        if (string.Equals(request.VerificationStatusCode, VerificationStatusCodes.PlatformVerified, StringComparison.Ordinal)
            && !VerifiedProducerTypes.Contains(request.ProducerTypeCode))
        {
            return TruthWriteResult<IngestFactResult>.Fail(
                ProductTruthErrorCodes.InvalidVocabulary,
                "Platform verification requires a manufacturer, laboratory, or telemetry producer.");
        }

        var sourceReference = request.Source.SourceReference.Trim();
        var existingSource = await context.ProductSources
            .FirstOrDefaultAsync(item => item.SourceReference == sourceReference, cancellationToken)
            .ConfigureAwait(false);

        if (existingSource is not null
            && !string.Equals(existingSource.SourceTypeCode, request.Source.SourceTypeCode, StringComparison.Ordinal))
        {
            return TruthWriteResult<IngestFactResult>.Fail(
                ProductTruthErrorCodes.SourceMismatch, "This source reference is already registered with another source type.");
        }

        Guid? attributeDefinitionId = null;

        if (!string.IsNullOrWhiteSpace(request.AttributeCode))
        {
            var attribute = await context.AttributeDefinitions
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    item => item.AttributeCode == request.AttributeCode.Trim()
                            && item.PrimaryCategoryId == product.CategoryId,
                    cancellationToken)
                .ConfigureAwait(false);

            if (attribute is null)
            {
                return TruthWriteResult<IngestFactResult>.Fail(
                    ProductTruthErrorCodes.InvalidFact, "The attribute code is not defined for this product category.");
            }

            attributeDefinitionId = attribute.AttributeDefinitionId;
        }

        var factName = request.FactName.Trim();
        var valueKey = ValueKey(request.TextValue, request.NumericValue, request.BooleanValue);
        var candidates = await context.ProductFacts
            .AsNoTracking()
            .Include(fact => fact.PrimarySource)
            .Where(fact => fact.ProductId == productId
                           && !fact.IsSuperseded
                           && fact.FactName == factName
                           && fact.AttributeDefinitionId == attributeDefinitionId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var duplicate = candidates.FirstOrDefault(fact =>
            string.Equals(fact.PrimarySource?.SourceReference, sourceReference, StringComparison.Ordinal)
            && string.Equals(fact.ProducerTypeCode, request.ProducerTypeCode, StringComparison.Ordinal)
            && string.Equals(ValueKey(fact.TextValue, fact.NumericValue, fact.BooleanValue), valueKey, StringComparison.Ordinal));

        if (duplicate is not null)
        {
            return TruthWriteResult<IngestFactResult>.Ok(new IngestFactResult(duplicate.ProductFactId, false));
        }

        Guid? evidenceSubmissionId = null;

        if (request.EvidenceSubmissionId is { } submittedId)
        {
            var evidence = await context.EvidenceSubmissions
                .AsNoTracking()
                .Include(item => item.ProductAsset)
                .FirstOrDefaultAsync(item => item.EvidenceSubmissionId == submittedId, cancellationToken)
                .ConfigureAwait(false);

            if (evidence is null || evidence.ProductAsset?.ProductId != productId)
            {
                return TruthWriteResult<IngestFactResult>.Fail(
                    ProductTruthErrorCodes.EvidenceMismatch, "The evidence submission belongs to a different product.");
            }

            evidenceSubmissionId = submittedId;
        }

        var now = timeProvider.GetUtcNow();
        var source = existingSource ?? new ProductSource
        {
            SourceTypeCode = request.Source.SourceTypeCode,
            SourceReference = sourceReference,
            PublisherName = string.IsNullOrWhiteSpace(request.Source.PublisherName)
                ? null
                : request.Source.PublisherName.Trim(),
            Url = string.IsNullOrWhiteSpace(request.Source.Url) ? null : request.Source.Url.Trim(),
            RetrievedAt = now
        };

        if (existingSource is null)
        {
            context.ProductSources.Add(source);
        }

        var fact = new ProductFact
        {
            ProductId = productId,
            AttributeDefinitionId = attributeDefinitionId,
            FactName = factName,
            TextValue = request.TextValue?.Trim(),
            NumericValue = request.NumericValue,
            BooleanValue = request.BooleanValue,
            NormalizedValue = AttributeValueNormalizer.ForFact(request.TextValue?.Trim(), request.BooleanValue),
            UnitCode = string.IsNullOrWhiteSpace(request.UnitCode) ? null : request.UnitCode.Trim(),
            ProducerTypeCode = request.ProducerTypeCode,
            PrimarySourceId = source.ProductSourceId,
            ConfidenceLevelCode = request.ConfidenceLevelCode,
            VerificationStatusCode = request.VerificationStatusCode,
            IsUnsourced = false,
            IsSuperseded = false,
            RecordedAt = now
        };

        context.ProductFacts.Add(fact);

        if (evidenceSubmissionId is not null)
        {
            context.FactEvidenceLinks.Add(new FactEvidenceLink
            {
                ProductFactId = fact.ProductFactId,
                EvidenceSubmissionId = evidenceSubmissionId.Value
            });
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        auditRecorder.Record(new AuditEvent(
            "product_truth.fact.ingested",
            "ProductFact",
            fact.ProductFactId.ToString(),
            "success",
            actorId.ToString(),
            Metadata: new Dictionary<string, string>
            {
                ["productId"] = productId.ToString(),
                ["producerType"] = request.ProducerTypeCode,
                ["verification"] = request.VerificationStatusCode
            },
            OccurredAtUtc: now));

        return TruthWriteResult<IngestFactResult>.Ok(new IngestFactResult(fact.ProductFactId, true));
    }

    public async Task<TruthWriteResult<RecordedConflictResult>> RecordConflictAsync(
        Guid productId,
        Guid productFactId,
        RecordConflictRequest request,
        Guid actorId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (productFactId == request.OtherProductFactId)
        {
            return TruthWriteResult<RecordedConflictResult>.Fail(
                ProductTruthErrorCodes.InvalidFact, "A fact cannot conflict with itself.");
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            return TruthWriteResult<RecordedConflictResult>.Fail(
                ProductTruthErrorCodes.InvalidFact, "A conflict description is required.");
        }

        var facts = await context.ProductFacts
            .AsNoTracking()
            .Where(fact => fact.ProductId == productId
                           && (fact.ProductFactId == productFactId || fact.ProductFactId == request.OtherProductFactId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (facts.Count != 2)
        {
            return TruthWriteResult<RecordedConflictResult>.Fail(
                ProductTruthErrorCodes.FactNotFound, "Both facts must exist on this product.");
        }

        var duplicate = await context.InformationConflicts
            .AnyAsync(conflict =>
                (conflict.ProductFactAId == productFactId && conflict.ProductFactBId == request.OtherProductFactId)
                || (conflict.ProductFactAId == request.OtherProductFactId && conflict.ProductFactBId == productFactId),
                cancellationToken)
            .ConfigureAwait(false);

        if (duplicate)
        {
            return TruthWriteResult<RecordedConflictResult>.Fail(
                ProductTruthErrorCodes.ConflictExists, "A conflict is already recorded for this pair.");
        }

        var now = timeProvider.GetUtcNow();
        var conflict = new InformationConflict
        {
            ProductFactAId = productFactId,
            ProductFactBId = request.OtherProductFactId,
            Description = request.Description.Trim(),
            DetectedAt = now
        };

        context.InformationConflicts.Add(conflict);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        auditRecorder.Record(new AuditEvent(
            "product_truth.conflict.recorded",
            "InformationConflict",
            conflict.InformationConflictId.ToString(),
            "success",
            actorId.ToString(),
            OccurredAtUtc: now));

        return TruthWriteResult<RecordedConflictResult>.Ok(new RecordedConflictResult(conflict.InformationConflictId));
    }

    private static string ValueKey(string? text, decimal? numeric, bool? boolean)
    {
        if (text is not null)
        {
            return $"t:{text.Trim()}";
        }

        if (numeric is not null)
        {
            return $"n:{numeric.Value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)}";
        }

        return $"b:{boolean?.ToString().ToLowerInvariant()}";
    }
}

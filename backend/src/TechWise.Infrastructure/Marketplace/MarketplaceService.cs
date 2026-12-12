using Microsoft.EntityFrameworkCore;
using TechWise.Application.Catalog;
using TechWise.Application.Marketplace;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Marketplace;

/// <summary>
/// Second-life marketplace lifecycle.
/// <para>
/// Eligibility is computed deterministically from stored state: the seller must be the current
/// owner, the asset must have a platform-origin purchase, no blocking condition may be active, and
/// at least one piece of submitted evidence must have been assessed as accepted. A submitted
/// listing or a piece of evidence alone never establishes eligibility (BR-11).
/// </para>
/// <para>
/// Listing state transitions are executed as a single guarded UPDATE
/// (<c>WHERE StatusCode = expected</c>). That is the optimistic concurrency control for the listing
/// state machine: a concurrent transition that already moved the row affects zero rows, and the
/// caller receives a conflict instead of a lost update.
/// </para>
/// <para>
/// Ownership transfer closes the current period and opens a new one. Transfer is permitted only
/// from a publicly available listing after a paid order has been recorded by the commerce layer.
/// Payment lives on the order; the transfer records no escrow and makes no delivery claim.
/// </para>
/// </summary>
public sealed class MarketplaceService(TechWiseDbContext context, TimeProvider timeProvider) : IMarketplaceService
{


    public async Task<IReadOnlyList<ListingSummary>> GetMarketAsync(
        string? categoryCode,
        decimal? maxPrice,
        CancellationToken cancellationToken = default)
    {
        var query = context.ResaleListings
            .AsNoTracking()
            .Where(listing => ListingStatusCodes.Live.Contains(listing.StatusCode));

        if (!string.IsNullOrWhiteSpace(categoryCode))
        {
            query = query.Where(listing => listing.ProductAsset!.Product!.Category!.CategoryCode == categoryCode);
        }

        if (maxPrice is { } ceiling)
        {
            query = query.Where(listing => listing.AskingPrice <= ceiling);
        }

        return await query
            .OrderByDescending(listing => listing.PublishedAt ?? listing.CreatedAt)
            .Select(listing => new ListingSummary(
                listing.ResaleListingId,
                listing.ProductAssetId,
                listing.ProductAsset!.Product!.Name,
                listing.ProductAsset!.Product!.BrandReference,
                listing.Title,
                listing.AskingPrice,
                listing.CurrencyCode,
                listing.StatusCode,
                listing.SellerConditionGradeCode,
                listing.CreatedAt,
                listing.PublishedAt,
                listing.ProductAsset!.Product!.Images
                    .OrderBy(image => image.DisplayOrder)
                    .Select(image => new ProductImageSummary(
                        image.ProductImageId,
                        image.ImageUrl,
                        image.AltText,
                        image.Caption,
                        image.SourceReference,
                        image.LicenseCode,
                        image.IsIllustrative))
                    .ToList(),
                listing.ProductAsset!.Product!.Category!.CategoryCode,
                context.ConditionAssessments
                    .Where(assessment => assessment.ProductAssetId == listing.ProductAssetId && !assessment.IsSuperseded)
                    .OrderByDescending(assessment => assessment.AssessedAt)
                    .Select(assessment => assessment.GradeCode)
                    .FirstOrDefault(),
                context.ListingEligibilityAssessments
                    .Where(assessment => assessment.ResaleListingId == listing.ResaleListingId)
                    .OrderByDescending(assessment => assessment.AssessedAt)
                    .Select(assessment => assessment.OutcomeCode)
                    .FirstOrDefault(),
                context.EvidenceAssessments
                    .Any(assessment => assessment.EvidenceSubmission!.ResaleListingId == listing.ResaleListingId
                                       && !assessment.IsSuperseded
                                       && assessment.OutcomeCode == EvidenceAssessmentOutcomeCodes.Accepted)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<ListingDetail?> GetListingAsync(
        Guid listingId,
        Guid? requesterId,
        bool canReview,
        CancellationToken cancellationToken = default)
    {
        var listing = await context.ResaleListings
            .AsNoTracking()
            .Include(item => item.ProductAsset).ThenInclude(asset => asset!.Product).ThenInclude(product => product!.Images)
            .Include(item => item.ProductAsset).ThenInclude(asset => asset!.Product).ThenInclude(product => product!.Category)
            .Include(item => item.ProductAsset).ThenInclude(asset => asset!.Identifiers)
            .Include(item => item.ProductAsset).ThenInclude(asset => asset!.OwnershipPeriods)
            .Include(item => item.Seller)
            .Include(item => item.StatusEvents)
            .Include(item => item.Photos)
            .Include(item => item.EvidenceSubmissions).ThenInclude(submission => submission.Items)
            .Include(item => item.EvidenceSubmissions).ThenInclude(submission => submission.Assessments)
            .Include(item => item.EligibilityAssessments).ThenInclude(assessment => assessment.EvidenceBasis)
            .Include(item => item.EligibilityAssessments).ThenInclude(assessment => assessment.OwnershipBasis)
            .Include(item => item.EligibilityAssessments).ThenInclude(assessment => assessment.ConditionBasis)
                .ThenInclude(basis => basis.ConditionAssessment)
            // Multiple collection includes in one statement multiply rows (cartesian explosion) and
            // push LocalDB past the 30-second command timeout under test load. Split queries load
            // each collection separately and keep listing detail responsive.
            .AsSplitQuery()
            .FirstOrDefaultAsync(item => item.ResaleListingId == listingId, cancellationToken)
            .ConfigureAwait(false);

        if (listing is null)
        {
            return null;
        }

        var isOwner = requesterId is not null && listing.SellerUserId == requesterId;

        if (!isOwner && !canReview && !ListingStatusCodes.Live.Contains(listing.StatusCode) && listing.StatusCode != ListingStatusCodes.Eligible)
        {
            return null;
        }

        var platformCondition = await context.ConditionAssessments
            .AsNoTracking()
            .Where(assessment => assessment.ProductAssetId == listing.ProductAssetId && !assessment.IsSuperseded)
            .OrderByDescending(assessment => assessment.AssessedAt)
            .Select(assessment => new
            {
                assessment.GradeCode,
                assessment.Detail,
                assessment.AssessedAt
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var sellerClaim = await context.ConditionClaims
            .AsNoTracking()
            .Where(claim => claim.ProductAssetId == listing.ProductAssetId)
            .OrderByDescending(claim => claim.ClaimedAt)
            .Select(claim => new { claim.ClaimedGradeCode, claim.Statement, claim.ClaimedAt })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var latestEligibility = listing.EligibilityAssessments
            .OrderByDescending(assessment => assessment.AssessedAt)
            .FirstOrDefault();

        var evidence = listing.EvidenceSubmissions
            .OrderByDescending(submission => submission.SubmittedAt)
            .Select(submission =>
            {
                var assessment = submission.Assessments
                    .OrderByDescending(item => item.AssessedAt)
                    .FirstOrDefault();

                return new EvidenceSummary(
                    submission.EvidenceSubmissionId,
                    submission.PurposeCode,
                    submission.ReviewStatusCode,
                    submission.SubmittedAt,
                    submission.Items.Select(item => item.EvidenceTypeCode).Distinct(StringComparer.Ordinal).ToList(),
                    assessment?.OutcomeCode,
                    assessment?.Detail,
                    assessment is not null,
                    submission.Items.Select(item => item.EvidenceItemId).ToList(),
                    submission.Items.Sum(item => item.OriginalSizeBytes ?? item.SizeBytes),
                    submission.Items.Sum(item => item.SizeBytes));
            })
            .ToList();

        var priceHistory = await context.PriceRecords
            .AsNoTracking()
            .Where(record => record.ResaleListingId == listingId)
            .OrderBy(record => record.RecordedAt)
            .Select(record => new PriceHistoryView(
                record.PriceTypeCode,
                record.Amount,
                record.CurrencyCode,
                record.SourceReference,
                record.RecordedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var originPurchase = await context.Purchases
            .AsNoTracking()
            .Where(purchase => purchase.ProductAssetId == listing.ProductAssetId)
            .OrderBy(purchase => purchase.PurchasedAt)
            .Select(purchase => new { purchase.AcquisitionChannelCode, purchase.PurchasedAt })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var hasOpenBlockingCondition = await context.BlockingConditions
            .AsNoTracking()
            .AnyAsync(condition => condition.ProductAssetId == listing.ProductAssetId
                                   && condition.IsBlocking
                                   && condition.ResolvedAt == null,
                cancellationToken)
            .ConfigureAwait(false);

        var blockingConditions = await context.BlockingConditions
            .AsNoTracking()
            .Where(condition => condition.ProductAssetId == listing.ProductAssetId)
            .OrderByDescending(condition => condition.RaisedAt)
            .Select(condition => new BlockingConditionView(
                condition.BlockingConditionId,
                condition.ProductAssetId,
                condition.ResaleListingId,
                condition.ConditionTypeCode,
                condition.Description,
                condition.IsBlocking,
                condition.RaisedAt,
                condition.ResolvedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var category = listing.ProductAsset?.Product?.Category;
        var policy = CategoryMarketplacePolicy.For(category);

        var acceptedEvidenceTypes = evidence
            .Where(item => string.Equals(item.AssessmentOutcome, EvidenceAssessmentOutcomeCodes.Accepted, StringComparison.Ordinal))
            .SelectMany(item => item.ItemTypes)
            .ToHashSet(StringComparer.Ordinal);

        var evidenceChecklist = policy.RequiredEvidence
            .Select(requirement => new CategoryEvidenceChecklistItem(
                requirement.EvidenceTypeCode,
                requirement.Label,
                requirement.IsMandatory,
                acceptedEvidenceTypes.Contains(requirement.EvidenceTypeCode)))
            .ToList();

        var identifier = listing.ProductAsset?.Identifiers
            .OrderBy(item => item.RecordedAt)
            .LastOrDefault();

        var lifecycle = listing.ProductAsset is null
            ? null
            : new AssetLifecycleView(
                identifier?.IdentifierTypeCode,
                MaskIdentifier(identifier?.IdentifierValue),
                listing.ProductAsset.FirstAcquiredAt,
                originPurchase?.AcquisitionChannelCode,
                originPurchase?.PurchasedAt,
                listing.ProductAsset.OwnershipPeriods.Count,
                listing.ProductAsset.StatusCode);

        return new ListingDetail(
            listing.ResaleListingId,
            listing.ProductAssetId,
            listing.ProductAsset?.ProductId ?? Guid.Empty,
            listing.ProductAsset?.Product?.Name ?? string.Empty,
            listing.ProductAsset?.Product?.BrandReference ?? string.Empty,
            listing.Title,
            listing.Description,
            listing.AskingPrice,
            listing.CurrencyCode,
            listing.StatusCode,
            listing.SellerConditionGradeCode,
            platformCondition?.GradeCode,
            listing.Seller?.DisplayName ?? "TechWise seller",
            listing.CreatedAt,
            listing.PublishedAt,
            latestEligibility?.OutcomeCode,
            latestEligibility?.AssessedAt,
            evidence,
            listing.StatusEvents
                .OrderByDescending(statusEvent => statusEvent.OccurredAt)
                .Select(statusEvent => new ListingStatusView(
                    statusEvent.FromStatusCode,
                    statusEvent.ToStatusCode,
                    statusEvent.Reason,
                    statusEvent.OccurredAt))
                .ToList(),
            isOwner,
            IsPurchasable: !isOwner && ListingStatusCodes.Live.Contains(listing.StatusCode),
            listing.ProductAsset?.Product?.Images
                .OrderBy(image => image.DisplayOrder)
                .Select(image => new ProductImageSummary(
                    image.ProductImageId,
                    image.ImageUrl,
                    image.AltText,
                    image.Caption,
                    image.SourceReference,
                    image.LicenseCode,
                    image.IsIllustrative))
                .ToList() ?? [],
            CategoryCode: listing.ProductAsset?.Product?.Category?.CategoryCode ?? string.Empty,
            ProductModelNumber: listing.ProductAsset?.Product?.ModelNumber ?? string.Empty,
            SellerConditionStatement: sellerClaim?.Statement,
            SellerConditionClaimedAt: sellerClaim?.ClaimedAt,
            PlatformConditionAssessedAt: platformCondition?.AssessedAt,
            PlatformConditionDetail: platformCondition?.Detail,
            EligibilityDetail: latestEligibility?.Detail,
            EligibilityOwnershipBasisCount: latestEligibility?.OwnershipBasis.Count ?? 0,
            EligibilityEvidenceBasisCount: latestEligibility?.EvidenceBasis.Count ?? 0,
            EligibilityConditionGrade: latestEligibility?.ConditionBasis
                .Select(basis => basis.ConditionAssessment?.GradeCode)
                .FirstOrDefault(grade => grade is not null),
            PriceHistory: priceHistory,
            AssetLifecycle: lifecycle,
            HasOpenBlockingCondition: hasOpenBlockingCondition,
            BlockingConditions: blockingConditions,
            SealConditionCode: listing.SealConditionCode,
            ResaleAllowed: policy.ResaleAllowed,
            RequiresSealedItem: policy.RequiresSealedItem,
            CategoryEvidenceChecklist: evidenceChecklist,
            Photos: listing.Photos
                .OrderBy(photo => photo.DisplayOrder)
                .Select(photo => new ListingPhotoSummary(
                    photo.ListingPhotoId,
                    photo.ResaleListingId,
                    photo.FileName,
                    photo.ContentType,
                    photo.OriginalSizeBytes,
                    photo.SizeBytes,
                    photo.PixelWidth,
                    photo.PixelHeight,
                    photo.DisplayOrder,
                    photo.CreatedAt,
                    $"/api/v1/marketplace/listings/{photo.ResaleListingId}/photos/{photo.ListingPhotoId}/file"))
                .ToList());
    }

    private static string? MaskIdentifier(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();

        return trimmed.Length <= 4
            ? new string('•', trimmed.Length)
            : new string('•', Math.Min(6, trimmed.Length - 4)) + trimmed[^4..];
    }

    public async Task<IReadOnlyList<ListingSummary>> GetMyListingsAsync(Guid sellerId, CancellationToken cancellationToken = default)
    {
        return await context.ResaleListings
            .AsNoTracking()
            .Where(listing => listing.SellerUserId == sellerId)
            .OrderByDescending(listing => listing.UpdatedAt)
            .Select(listing => new ListingSummary(
                listing.ResaleListingId,
                listing.ProductAssetId,
                listing.ProductAsset!.Product!.Name,
                listing.ProductAsset!.Product!.BrandReference,
                listing.Title,
                listing.AskingPrice,
                listing.CurrencyCode,
                listing.StatusCode,
                listing.SellerConditionGradeCode,
                listing.CreatedAt,
                listing.PublishedAt,
                listing.ProductAsset!.Product!.Images
                    .OrderBy(image => image.DisplayOrder)
                    .Select(image => new ProductImageSummary(
                        image.ProductImageId,
                        image.ImageUrl,
                        image.AltText,
                        image.Caption,
                        image.SourceReference,
                        image.LicenseCode,
                        image.IsIllustrative))
                    .ToList(),
                listing.ProductAsset!.Product!.Category!.CategoryCode,
                context.ConditionAssessments
                    .Where(assessment => assessment.ProductAssetId == listing.ProductAssetId && !assessment.IsSuperseded)
                    .OrderByDescending(assessment => assessment.AssessedAt)
                    .Select(assessment => assessment.GradeCode)
                    .FirstOrDefault(),
                context.ListingEligibilityAssessments
                    .Where(assessment => assessment.ResaleListingId == listing.ResaleListingId)
                    .OrderByDescending(assessment => assessment.AssessedAt)
                    .Select(assessment => assessment.OutcomeCode)
                    .FirstOrDefault(),
                context.EvidenceAssessments
                    .Any(assessment => assessment.EvidenceSubmission!.ResaleListingId == listing.ResaleListingId
                                       && !assessment.IsSuperseded
                                       && assessment.OutcomeCode == EvidenceAssessmentOutcomeCodes.Accepted)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<ListingActionResult> CreateListingAsync(
        Guid sellerId,
        CreateListingRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.AskingPrice <= 0m)
        {
            return new ListingActionResult(null, "invalid_price", "Asking price must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 300)
        {
            return new ListingActionResult(null, "invalid_title", "A listing title of at most 300 characters is required.");
        }

        if (request.Description is { Length: > 2000 })
        {
            return new ListingActionResult(null, "invalid_description", "The description must be at most 2000 characters.");
        }

        if (request.ConditionStatement is { Length: > 2000 })
        {
            return new ListingActionResult(null, "invalid_condition_statement", "The condition statement must be at most 2000 characters.");
        }

        if (request.IdentifierTypeCode is { Length: > 48 } || request.IdentifierValue is { Length: > 200 })
        {
            return new ListingActionResult(null, "invalid_identifier", "The asset identifier type or value is too long.");
        }

        var sellerGrade = string.IsNullOrWhiteSpace(request.SellerConditionGradeCode)
            ? ConditionGradeCodes.NotAssessed
            : request.SellerConditionGradeCode.Trim();

        if (sellerGrade == ConditionGradeCodes.Unknown
            || !ConditionGradeCodes.All.Contains(sellerGrade, StringComparer.Ordinal))
        {
            return new ListingActionResult(null, "invalid_condition_grade", "The seller condition grade is not a recognised grade.");
        }

        var asset = await context.ProductAssets
            .AsNoTracking()
            .Include(item => item.Product)
            .ThenInclude(product => product!.Images)
            .Include(item => item.Product)
            .ThenInclude(product => product!.Category)
            .FirstOrDefaultAsync(item => item.ProductAssetId == request.ProductAssetId, cancellationToken)
            .ConfigureAwait(false);

        if (asset is null)
        {
            return new ListingActionResult(null, "asset_not_found", "The product asset does not exist.");
        }

        var policy = CategoryMarketplacePolicy.For(asset.Product?.Category);

        if (!policy.ResaleAllowed)
        {
            return new ListingActionResult(
                null,
                "resale_not_supported",
                "This category does not support second-life resale.");
        }

        var sealCondition = string.IsNullOrWhiteSpace(request.SealConditionCode)
            ? SealConditionCodes.NotApplicable
            : request.SealConditionCode.Trim();

        if (!SealConditionCodes.All.Contains(sealCondition, StringComparer.Ordinal))
        {
            return new ListingActionResult(null, "invalid_seal_condition", "The seal condition is not recognised.");
        }

        if (policy.RequiresSealedItem && sealCondition != SealConditionCodes.Unopened)
        {
            return new ListingActionResult(
                null,
                "sealed_item_required",
                "This category only accepts second-life listings of unopened, sealed items.");
        }

        var activePeriod = await context.OwnershipPeriods
            .AsNoTracking()
            .FirstOrDefaultAsync(period => period.ProductAssetId == asset.ProductAssetId
                                           && period.StatusCode == OwnershipPeriodStatusCodes.Active
                                           && period.PeriodEndAt == null,
                cancellationToken)
            .ConfigureAwait(false);

        if (activePeriod is null || activePeriod.UserId != sellerId)
        {
            return new ListingActionResult(null, "ownership_required", "Only the current owner may list this product asset.");
        }

        var blocked = await context.BlockingConditions
            .AnyAsync(condition => condition.ProductAssetId == asset.ProductAssetId
                                   && condition.IsBlocking
                                   && condition.ResolvedAt == null,
                cancellationToken)
            .ConfigureAwait(false);

        if (blocked)
        {
            return new ListingActionResult(null, "asset_blocked", "An active blocking condition prevents listing this product asset.");
        }

        var liveListing = await context.ResaleListings
            .AnyAsync(listing => listing.ProductAssetId == asset.ProductAssetId
                                 && (ListingStatusCodes.Live.Contains(listing.StatusCode)
                                     || listing.StatusCode == ListingStatusCodes.Submitted
                                     || listing.StatusCode == ListingStatusCodes.InReview
                                     || listing.StatusCode == ListingStatusCodes.Eligible),
                cancellationToken)
            .ConfigureAwait(false);

        if (liveListing)
        {
            return new ListingActionResult(null, "listing_already_active", "This product asset already has an active listing.");
        }

        var now = timeProvider.GetUtcNow();

        var listing = new ResaleListing
        {
            ProductAssetId = asset.ProductAssetId,
            SellerUserId = sellerId,
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            AskingPrice = request.AskingPrice,
            CurrencyCode = asset.Product?.CurrencyCode ?? "EGP",
            StatusCode = ListingStatusCodes.Draft,
            SellerConditionGradeCode = sellerGrade,
            SealConditionCode = policy.RequiresSealedItem
                ? SealConditionCodes.Unopened
                : sealCondition,
            CreatedAt = now,
            UpdatedAt = now
        };

        listing.StatusEvents.Add(new ListingStatusEvent
        {
            FromStatusCode = ListingStatusCodes.Draft,
            ToStatusCode = ListingStatusCodes.Draft,
            Reason = "Listing created as a draft.",
            ActorUserId = sellerId,
            OccurredAt = now
        });

        listing.PriceRecords.Add(new PriceRecord
        {
            PriceTypeCode = PriceRecordTypeCodes.Asking,
            Amount = request.AskingPrice,
            CurrencyCode = listing.CurrencyCode,
            RecordedAt = now
        });

        // Seller-reported condition is stored as a claim, never as a platform assessment (BR-09).
        if (sellerGrade != ConditionGradeCodes.NotAssessed || !string.IsNullOrWhiteSpace(request.ConditionStatement))
        {
            context.ConditionClaims.Add(new ConditionClaim
            {
                ProductAssetId = asset.ProductAssetId,
                ClaimedByUserId = sellerId,
                ClaimedGradeCode = sellerGrade,
                Statement = string.IsNullOrWhiteSpace(request.ConditionStatement)
                    ? null
                    : request.ConditionStatement.Trim(),
                ClaimedAt = now
            });
        }

        if (!string.IsNullOrWhiteSpace(request.IdentifierTypeCode) && !string.IsNullOrWhiteSpace(request.IdentifierValue))
        {
            var identifierValue = request.IdentifierValue.Trim();
            var identifierExists = await context.ProductAssetIdentifiers
                .AnyAsync(identifier => identifier.ProductAssetId == asset.ProductAssetId
                                        && identifier.IdentifierTypeCode == request.IdentifierTypeCode.Trim()
                                        && identifier.IdentifierValue == identifierValue,
                    cancellationToken)
                .ConfigureAwait(false);

            if (!identifierExists)
            {
                context.ProductAssetIdentifiers.Add(new ProductAssetIdentifier
                {
                    ProductAssetId = asset.ProductAssetId,
                    IdentifierTypeCode = request.IdentifierTypeCode.Trim(),
                    IdentifierValue = identifierValue,
                    RecordedAt = now
                });
            }
        }

        context.ResaleListings.Add(listing);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new ListingActionResult(
            new ListingSummary(
                listing.ResaleListingId,
                listing.ProductAssetId,
                asset.Product?.Name ?? string.Empty,
                asset.Product?.BrandReference ?? string.Empty,
                listing.Title,
                listing.AskingPrice,
                listing.CurrencyCode,
                listing.StatusCode,
                listing.SellerConditionGradeCode,
                listing.CreatedAt,
                listing.PublishedAt,
                asset.Product?.Images
                    .OrderBy(image => image.DisplayOrder)
                    .Select(image => new ProductImageSummary(
                        image.ProductImageId,
                        image.ImageUrl,
                        image.AltText,
                        image.Caption,
                        image.SourceReference,
                        image.LicenseCode,
                        image.IsIllustrative))
                    .ToList() ?? [],
                asset.Product?.Category?.CategoryCode ?? string.Empty),
            null,
            null);
    }

    public async Task<ListingActionResult> SubmitListingAsync(
        Guid sellerId,
        Guid listingId,
        CancellationToken cancellationToken = default)
    {
        var listing = await FindSellerListingAsync(sellerId, listingId, cancellationToken).ConfigureAwait(false);

        if (listing is null)
        {
            return new ListingActionResult(null, "listing_not_found", "The listing does not exist or does not belong to you.");
        }

        if (listing.StatusCode != ListingStatusCodes.Draft)
        {
            return new ListingActionResult(null, "invalid_transition", "Only a draft listing can be submitted for review.");
        }

        var now = timeProvider.GetUtcNow();

        if (!await ApplyStatusAsync(
                listingId,
                ListingStatusCodes.Draft,
                ListingStatusCodes.Submitted,
                "Submitted for eligibility review.",
                sellerId,
                now,
                markSubmitted: true,
                markPublished: false,
                cancellationToken).ConfigureAwait(false))
        {
            return new ListingActionResult(null, "invalid_transition", "The listing state changed before this request could be applied.");
        }

        return new ListingActionResult(WithStatus(listing, ListingStatusCodes.Submitted, submittedAt: now), null, null);
    }

    public async Task<ListingActionResult> PublishListingAsync(
        Guid sellerId,
        Guid listingId,
        CancellationToken cancellationToken = default)
    {
        var listing = await FindSellerListingAsync(sellerId, listingId, cancellationToken).ConfigureAwait(false);

        if (listing is null)
        {
            return new ListingActionResult(null, "listing_not_found", "The listing does not exist or does not belong to you.");
        }

        var latestEligibility = await context.ListingEligibilityAssessments
            .AsNoTracking()
            .Where(assessment => assessment.ResaleListingId == listingId)
            .OrderByDescending(assessment => assessment.AssessedAt)
            .Select(assessment => assessment.OutcomeCode)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (latestEligibility is null)
        {
            return new ListingActionResult(
                null,
                "not_eligible",
                "The listing cannot be published until a platform eligibility assessment returns Eligible.");
        }

        if (latestEligibility != EligibilityOutcomeCodes.Eligible)
        {
            return new ListingActionResult(
                null,
                "not_eligible",
                "The latest platform eligibility assessment did not return Eligible.");
        }

        if (listing.StatusCode is not (ListingStatusCodes.Eligible or ListingStatusCodes.Submitted))
        {
            return new ListingActionResult(null, "invalid_transition", "Only an eligible listing can be published.");
        }

        var now = timeProvider.GetUtcNow();

        if (!await ApplyStatusAsync(
                listingId,
                listing.StatusCode,
                ListingStatusCodes.Active,
                "Listing published to the second-life marketplace.",
                sellerId,
                now,
                markSubmitted: false,
                markPublished: true,
                cancellationToken).ConfigureAwait(false))
        {
            return new ListingActionResult(null, "invalid_transition", "The listing state changed before this request could be applied.");
        }

        return new ListingActionResult(WithStatus(listing, ListingStatusCodes.Active, publishedAt: now), null, null);
    }

    public async Task<ListingActionResult> UpdatePriceAsync(
        Guid sellerId,
        Guid listingId,
        decimal askingPrice,
        CancellationToken cancellationToken = default)
    {
        if (askingPrice <= 0m)
        {
            return new ListingActionResult(null, "invalid_price", "Asking price must be greater than zero.");
        }

        var listing = await FindSellerListingAsync(sellerId, listingId, cancellationToken).ConfigureAwait(false);

        if (listing is null)
        {
            return new ListingActionResult(null, "listing_not_found", "The listing does not exist or does not belong to you.");
        }

        if (listing.StatusCode == ListingStatusCodes.Sold)
        {
            return new ListingActionResult(null, "invalid_transition", "A sold listing cannot be repriced.");
        }

        var now = timeProvider.GetUtcNow();

        var affected = await context.ResaleListings
            .Where(item => item.ResaleListingId == listingId && item.SellerUserId == sellerId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.AskingPrice, askingPrice)
                    .SetProperty(item => item.UpdatedAt, now),
                cancellationToken)
            .ConfigureAwait(false);

        if (affected == 0)
        {
            return new ListingActionResult(null, "listing_not_found", "The listing no longer exists.");
        }

        context.PriceRecords.Add(new PriceRecord
        {
            ResaleListingId = listingId,
            PriceTypeCode = PriceRecordTypeCodes.Asking,
            Amount = askingPrice,
            CurrencyCode = listing.CurrencyCode,
            SourceReference = "seller price change",
            RecordedAt = now
        });

        context.ListingStatusEvents.Add(new ListingStatusEvent
        {
            ResaleListingId = listingId,
            FromStatusCode = listing.StatusCode,
            ToStatusCode = listing.StatusCode,
            Reason = $"Asking price changed to {askingPrice:0.##} {listing.CurrencyCode}.",
            ActorUserId = sellerId,
            OccurredAt = now
        });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new ListingActionResult(
            WithStatus(listing, listing.StatusCode, askingPrice: askingPrice),
            null,
            null);
    }

    public async Task<EvidenceSummary?> SubmitEvidenceAsync(
        Guid sellerId,
        Guid listingId,
        SubmitEvidenceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var listing = await FindSellerListingAsync(sellerId, listingId, cancellationToken).ConfigureAwait(false);

        if (listing is null || listing.StatusCode == ListingStatusCodes.Sold)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(request.FileName) || request.FileName.Trim().Length > 260)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(request.StorageReference) || request.SizeBytes <= 0)
        {
            return null;
        }

        var strategy = context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            var now = timeProvider.GetUtcNow();
            var submission = new EvidenceSubmission
            {
                ProductAssetId = listing.ProductAssetId,
                ResaleListingId = listing.ResaleListingId,
                SubmittedByUserId = sellerId,
                PurposeCode = EvidencePurposeCodes.ListingEligibility,
                ReviewStatusCode = "Submitted",
                Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
                SubmittedAt = now
            };

            submission.Items.Add(new EvidenceItem
            {
                EvidenceTypeCode = string.IsNullOrWhiteSpace(request.EvidenceTypeCode) ? EvidenceTypeCodes.Other : request.EvidenceTypeCode,
                FileName = request.FileName.Trim(),
                ContentType = request.ContentType,
                SizeBytes = request.SizeBytes,
                OriginalSizeBytes = request.OriginalSizeBytes ?? request.SizeBytes,
                StorageReference = request.StorageReference.Trim(),
                Sha256 = request.Sha256,
                UploadedAt = now
            });

            context.EvidenceSubmissions.Add(submission);

            // A submission satisfies the category's recorded evidence requirement where one exists.
            // The requirement row is reference policy; the submission is still the seller's record.
            var requirement = await context.EvidenceRequirements
                .AsNoTracking()
                .Where(item => item.PrimaryCategoryId == listing.ProductAsset!.Product!.CategoryId
                               && item.PurposeCode == EvidencePurposeCodes.ListingEligibility)
                .OrderByDescending(item => item.IsMandatory)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

            if (requirement is not null)
            {
                submission.RequirementLinks.Add(new SubmissionRequirementLink
                {
                    EvidenceSubmissionId = submission.EvidenceSubmissionId,
                    EvidenceRequirementId = requirement.EvidenceRequirementId
                });
            }

            // Submitting evidence moves a submitted listing into review. The guarded UPDATE must
            // succeed or the whole submission is rolled back, so state and record cannot diverge.
            if (listing.StatusCode == ListingStatusCodes.Submitted)
            {
                var transitioned = await ApplyStatusAsync(
                    listingId,
                    ListingStatusCodes.Submitted,
                    ListingStatusCodes.InReview,
                    "Evidence submitted for assessment.",
                    sellerId,
                    now,
                    markSubmitted: false,
                    markPublished: false,
                    cancellationToken).ConfigureAwait(false);

                if (!transitioned)
                {
                    await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return null;
                }
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return new EvidenceSummary(
                submission.EvidenceSubmissionId,
                submission.PurposeCode,
                submission.ReviewStatusCode,
                submission.SubmittedAt,
                [request.EvidenceTypeCode ?? EvidenceTypeCodes.Other],
                null,
                null,
                IsAssessed: false,
                submission.Items.Select(item => item.EvidenceItemId).ToList(),
                request.OriginalSizeBytes ?? request.SizeBytes,
                request.SizeBytes);
        }).ConfigureAwait(false);
    }

    public async Task<EvidenceSummary?> AssessEvidenceAsync(
        Guid reviewerId,
        Guid listingId,
        Guid evidenceSubmissionId,
        EvidenceAssessmentRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!EvidenceAssessmentOutcomeCodes.All.Contains(request.OutcomeCode, StringComparer.Ordinal))
        {
            return null;
        }

        var submission = await context.EvidenceSubmissions
            .Include(item => item.Items)
            .Include(item => item.Assessments)
            .FirstOrDefaultAsync(
                item => item.EvidenceSubmissionId == evidenceSubmissionId && item.ResaleListingId == listingId,
                cancellationToken)
            .ConfigureAwait(false);

        if (submission is null)
        {
            return null;
        }

        var now = timeProvider.GetUtcNow();

        foreach (var previous in submission.Assessments.Where(assessment => !assessment.IsSuperseded))
        {
            previous.IsSuperseded = true;
        }

        var assessment = new EvidenceAssessment
        {
            EvidenceSubmissionId = submission.EvidenceSubmissionId,
            AssessedByUserId = reviewerId,
            OutcomeCode = request.OutcomeCode,
            ConfidenceLevelCode = ConfidenceLevelCodes.Unknown,
            Detail = string.IsNullOrWhiteSpace(request.Detail)
                ? "Assessed by a platform reviewer from the recorded submission. No physical inspection is implied."
                : request.Detail.Trim(),
            AssessedAt = now
        };

        submission.ReviewStatusCode = request.OutcomeCode;

        // Added explicitly as a new row: adding through the tracked navigation could be interpreted
        // as an update of an existing assessment because the identifier is client-generated.
        context.EvidenceAssessments.Add(assessment);

        // The evidence row can be touched by a concurrent reviewer decision; reload the stored
        // values once and reapply this decision rather than reporting a failure to the reviewer.
        if (!await SaveWithConcurrencyRetryAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        return new EvidenceSummary(
            submission.EvidenceSubmissionId,
            submission.PurposeCode,
            submission.ReviewStatusCode,
            submission.SubmittedAt,
            submission.Items.Select(item => item.EvidenceTypeCode).Distinct(StringComparer.Ordinal).ToList(),
            assessment.OutcomeCode,
            assessment.Detail,
            IsAssessed: true,
            submission.Items.Select(item => item.EvidenceItemId).ToList(),
            submission.Items.Sum(item => item.OriginalSizeBytes ?? item.SizeBytes),
            submission.Items.Sum(item => item.SizeBytes));
    }

    public async Task<EligibilityResult?> AssessEligibilityAsync(
        Guid reviewerId,
        Guid listingId,
        CancellationToken cancellationToken = default)
    {
        var listing = await context.ResaleListings
            .AsNoTracking()
            .Include(item => item.ProductAsset).ThenInclude(asset => asset!.Product).ThenInclude(product => product!.Category)
            .FirstOrDefaultAsync(item => item.ResaleListingId == listingId, cancellationToken)
            .ConfigureAwait(false);

        if (listing is null)
        {
            return null;
        }

        var policy = CategoryMarketplacePolicy.For(listing.ProductAsset?.Product?.Category);

        var satisfied = new List<string>();
        var unmet = new List<string>();
        var ineligible = false;

        var activePeriod = await context.OwnershipPeriods
            .AsNoTracking()
            .FirstOrDefaultAsync(period => period.ProductAssetId == listing.ProductAssetId
                                           && period.StatusCode == OwnershipPeriodStatusCodes.Active
                                           && period.PeriodEndAt == null,
                cancellationToken)
            .ConfigureAwait(false);

        var sellerIsOwner = activePeriod is not null && activePeriod.UserId == listing.SellerUserId;

        if (sellerIsOwner)
        {
            satisfied.Add("Seller is the validated current owner.");
        }
        else
        {
            unmet.Add("Seller is not the validated current owner.");
            ineligible = true;
        }

        // A purchase made through TechWise checkout is a platform acquisition. The legacy channel
        // label is accepted because purchases recorded before the vocabulary was centralised are
        // still genuine platform purchases, not third-party imports.
        var platformOrigin = await context.Purchases
            .AnyAsync(purchase => purchase.ProductAssetId == listing.ProductAssetId
                                  && AcquisitionChannelCodes.PlatformOrigin.Contains(purchase.AcquisitionChannelCode),
                cancellationToken)
            .ConfigureAwait(false);

        if (platformOrigin)
        {
            satisfied.Add("Product asset was originally acquired through the platform.");
        }
        else
        {
            unmet.Add("Product asset has no platform-origin acquisition record.");
            ineligible = true;
        }

        if (!policy.ResaleAllowed)
        {
            unmet.Add("This category does not support second-life resale.");
            ineligible = true;
        }
        else
        {
            satisfied.Add("The product's category supports second-life resale.");
        }

        if (policy.RequiresSealedItem)
        {
            if (listing.SealConditionCode == SealConditionCodes.Unopened)
            {
                satisfied.Add("The seller declared the item unopened and sealed, as this category requires.");
            }
            else
            {
                unmet.Add("This category only accepts unopened, sealed items.");
                ineligible = true;
            }
        }

        var blocked = await context.BlockingConditions
            .AnyAsync(condition => condition.ProductAssetId == listing.ProductAssetId
                                   && condition.IsBlocking
                                   && condition.ResolvedAt == null,
                cancellationToken)
            .ConfigureAwait(false);

        if (blocked)
        {
            unmet.Add("An active blocking condition or dispute exists on the asset.");
            ineligible = true;
        }
        else
        {
            satisfied.Add("No active blocking condition or dispute.");
        }

        var acceptedEvidence = await context.EvidenceAssessments
            .AsNoTracking()
            .Where(assessment => assessment.EvidenceSubmission!.ResaleListingId == listing.ResaleListingId
                                 && !assessment.IsSuperseded
                                 && assessment.OutcomeCode == EvidenceAssessmentOutcomeCodes.Accepted)
            .Select(assessment => new
            {
                assessment.EvidenceAssessmentId,
                assessment.EvidenceSubmissionId,
                ItemTypes = assessment.EvidenceSubmission!.Items
                    .Select(item => item.EvidenceTypeCode)
                    .ToList()
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var latestConditionAssessment = await context.ConditionAssessments
            .AsNoTracking()
            .Where(assessment => assessment.ProductAssetId == listing.ProductAssetId && !assessment.IsSuperseded)
            .OrderByDescending(assessment => assessment.AssessedAt)
            .Select(assessment => new { assessment.ConditionAssessmentId })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var hasEvidence = await context.EvidenceSubmissions
            .AnyAsync(submission => submission.ResaleListingId == listing.ResaleListingId, cancellationToken)
            .ConfigureAwait(false);

        if (!hasEvidence)
        {
            unmet.Add("No evidence has been submitted for this listing.");
        }
        else if (acceptedEvidence.Count == 0)
        {
            unmet.Add("Submitted evidence has not been assessed as accepted.");
        }
        else
        {
            satisfied.Add("Submitted evidence has been assessed as accepted.");
        }

        var acceptedTypes = acceptedEvidence
            .SelectMany(item => item.ItemTypes)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var requirement in policy.RequiredEvidence)
        {
            if (acceptedTypes.Contains(requirement.EvidenceTypeCode))
            {
                satisfied.Add($"Required evidence accepted: {requirement.Label}.");
            }
            else
            {
                unmet.Add($"Required evidence is missing or not accepted: {requirement.Label}.");
            }
        }

        if (policy.RequiresConditionAssessment)
        {
            if (latestConditionAssessment is null)
            {
                unmet.Add("No current platform condition assessment has been recorded.");
            }
            else
            {
                satisfied.Add("A platform condition assessment is recorded.");
            }
        }

        var now = timeProvider.GetUtcNow();
        var ownershipOutcome = sellerIsOwner && platformOrigin
            ? EligibilityOutcomeCodes.Eligible
            : EligibilityOutcomeCodes.Ineligible;

        var validation = new OwnershipValidation
        {
            ProductAssetId = listing.ProductAssetId,
            OwnershipPeriodId = activePeriod?.OwnershipPeriodId,
            ValidatedByUserId = reviewerId,
            OutcomeCode = ownershipOutcome,
            Detail = "Deterministic ownership and platform-origin check performed during listing eligibility.",
            ValidatedAt = now
        };

        context.OwnershipValidations.Add(validation);

        // A validation records the evidence it relied on. This is the persisted basis a reviewer and
        // an auditor can trace, separate from the evidence submission itself.
        foreach (var submissionId in acceptedEvidence.Select(item => item.EvidenceSubmissionId).Distinct())
        {
            context.ValidationEvidenceLinks.Add(new ValidationEvidenceLink
            {
                OwnershipValidationId = validation.OwnershipValidationId,
                EvidenceSubmissionId = submissionId
            });
        }

        // An ownership mismatch is a business-rule violation, so it is recorded as a blocking
        // condition instead of being reported once and forgotten.
        if (!sellerIsOwner)
        {
            var mismatchRecorded = await context.BlockingConditions
                .AnyAsync(condition => condition.ProductAssetId == listing.ProductAssetId
                                       && condition.ConditionTypeCode == "OwnershipMismatch"
                                       && condition.IsBlocking
                                       && condition.ResolvedAt == null,
                    cancellationToken)
                .ConfigureAwait(false);

            if (!mismatchRecorded)
            {
                context.BlockingConditions.Add(new BlockingCondition
                {
                    ProductAssetId = listing.ProductAssetId,
                    ResaleListingId = listing.ResaleListingId,
                    ConditionTypeCode = "OwnershipMismatch",
                    Description = "The listing seller is not the validated current owner of this product asset.",
                    IsBlocking = true,
                    RaisedAt = now,
                    RaisedByUserId = reviewerId
                });
            }
        }

        var outcome = unmet.Count == 0
            ? EligibilityOutcomeCodes.Eligible
            : ineligible
                ? EligibilityOutcomeCodes.Ineligible
                : EligibilityOutcomeCodes.Incomplete;

        var detail = outcome switch
        {
            EligibilityOutcomeCodes.Eligible =>
                "All eligibility requirements are satisfied. Submitting a listing does not itself prove eligibility; this assessment does.",
            EligibilityOutcomeCodes.Incomplete =>
                "Eligibility cannot be established yet: " + string.Join(" ", unmet),
            _ =>
                "Listing is not eligible: " + string.Join(" ", unmet)
        };

        var assessment = new ListingEligibilityAssessment
        {
            ResaleListingId = listing.ResaleListingId,
            ProductAssetId = listing.ProductAssetId,
            OutcomeCode = outcome,
            Detail = detail,
            AssessedByUserId = reviewerId,
            AssessedAt = now
        };

        assessment.OwnershipBasis.Add(new EligibilityOwnershipBasis
        {
            OwnershipValidationId = validation.OwnershipValidationId
        });

        foreach (var evidenceAssessmentId in acceptedEvidence.Select(item => item.EvidenceAssessmentId))
        {
            assessment.EvidenceBasis.Add(new EligibilityEvidenceBasis
            {
                EvidenceAssessmentId = evidenceAssessmentId
            });
        }

        if (latestConditionAssessment is not null)
        {
            assessment.ConditionBasis.Add(new EligibilityConditionBasis
            {
                ConditionAssessmentId = latestConditionAssessment.ConditionAssessmentId
            });
        }

        context.ListingEligibilityAssessments.Add(assessment);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Eligibility is re-assessable, but it must never silently unpublish a live listing. A
        // published listing already passed this check; a later re-assessment is recorded as history
        // and leaves the commercial state (Active/Reserved/Sold) untouched.
        var isPublished = ListingStatusCodes.Live.Contains(listing.StatusCode)
                          || listing.StatusCode == ListingStatusCodes.Sold;
        var newStatus = isPublished
            ? listing.StatusCode
            : outcome switch
            {
                EligibilityOutcomeCodes.Eligible => ListingStatusCodes.Eligible,
                EligibilityOutcomeCodes.Ineligible => ListingStatusCodes.Rejected,
                _ => ListingStatusCodes.InReview
            };

        if (newStatus != listing.StatusCode)
        {
            var transitioned = await ApplyStatusAsync(
                listingId,
                listing.StatusCode,
                newStatus,
                detail,
                reviewerId,
                now,
                markSubmitted: false,
                markPublished: false,
                cancellationToken).ConfigureAwait(false);

            if (!transitioned)
            {
                throw new InvalidOperationException(
                    "The listing state changed before the eligibility decision could be applied.");
            }
        }

        return new EligibilityResult(
            listing.ResaleListingId,
            outcome,
            satisfied,
            unmet,
            detail,
            now);
    }

    public async Task<ConditionAssessmentView?> AssessConditionAsync(
        Guid reviewerId,
        Guid listingId,
        ConditionAssessmentRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var grade = (request.GradeCode ?? string.Empty).Trim();
        var assessedGrades = new[]
        {
            ConditionGradeCodes.Excellent,
            ConditionGradeCodes.VeryGood,
            ConditionGradeCodes.Good,
            ConditionGradeCodes.Fair,
            ConditionGradeCodes.Poor
        };

        if (!assessedGrades.Contains(grade, StringComparer.Ordinal))
        {
            return null;
        }

        if (request.Detail is { Length: > 2000 })
        {
            return null;
        }

        var listing = await context.ResaleListings
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ResaleListingId == listingId, cancellationToken)
            .ConfigureAwait(false);

        if (listing is null)
        {
            return null;
        }

        var asset = await context.ProductAssets
            .FirstOrDefaultAsync(item => item.ProductAssetId == listing.ProductAssetId, cancellationToken)
            .ConfigureAwait(false);

        if (asset is null)
        {
            return null;
        }

        var now = timeProvider.GetUtcNow();

        var superseded = await context.ConditionAssessments
            .Where(item => item.ProductAssetId == asset.ProductAssetId && !item.IsSuperseded)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var previous in superseded)
        {
            previous.IsSuperseded = true;
        }

        var detail = string.IsNullOrWhiteSpace(request.Detail)
            ? "Recorded by a platform reviewer from the submitted listing and evidence. No physical inspection is implied."
            : request.Detail.Trim();

        var assessment = new ConditionAssessment
        {
            ProductAssetId = asset.ProductAssetId,
            AssessedByUserId = reviewerId,
            GradeCode = grade,
            Detail = detail,
            AssessedAt = now
        };

        context.ConditionAssessments.Add(assessment);
        asset.ConditionGradeCode = grade;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new ConditionAssessmentView(asset.ProductAssetId, grade, detail, now, "Platform reviewer");
    }

    public async Task<BlockingConditionView?> RaiseBlockingConditionAsync(
        Guid reviewerId,
        Guid listingId,
        BlockingConditionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var type = (request.ConditionTypeCode ?? string.Empty).Trim();
        var allowedTypes = new[] { "Dispute", "OwnershipMismatch", "Condition", "Policy" };

        if (!allowedTypes.Contains(type, StringComparer.Ordinal))
        {
            return null;
        }

        var description = (request.Description ?? string.Empty).Trim();

        if (description.Length is < 5 or > 1000)
        {
            return null;
        }

        var listing = await context.ResaleListings
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ResaleListingId == listingId, cancellationToken)
            .ConfigureAwait(false);

        if (listing is null)
        {
            return null;
        }

        var now = timeProvider.GetUtcNow();

        var condition = new BlockingCondition
        {
            ProductAssetId = listing.ProductAssetId,
            ResaleListingId = listingId,
            ConditionTypeCode = type,
            Description = description,
            IsBlocking = true,
            RaisedAt = now,
            RaisedByUserId = reviewerId
        };

        context.BlockingConditions.Add(condition);

        var asset = await context.ProductAssets
            .FirstOrDefaultAsync(item => item.ProductAssetId == listing.ProductAssetId, cancellationToken)
            .ConfigureAwait(false);

        if (asset is not null)
        {
            asset.StatusCode = AssetStatusCodeCodes.Blocked;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new BlockingConditionView(
            condition.BlockingConditionId,
            condition.ProductAssetId,
            condition.ResaleListingId,
            condition.ConditionTypeCode,
            condition.Description,
            condition.IsBlocking,
            condition.RaisedAt,
            condition.ResolvedAt);
    }

    public async Task<BlockingConditionView?> ResolveBlockingConditionAsync(
        Guid reviewerId,
        Guid blockingConditionId,
        CancellationToken cancellationToken = default)
    {
        _ = reviewerId;

        var condition = await context.BlockingConditions
            .FirstOrDefaultAsync(item => item.BlockingConditionId == blockingConditionId, cancellationToken)
            .ConfigureAwait(false);

        if (condition is null)
        {
            return null;
        }

        if (condition.ResolvedAt is null)
        {
            condition.ResolvedAt = timeProvider.GetUtcNow();
        }

        condition.IsBlocking = false;

        var stillBlocked = await context.BlockingConditions
            .AnyAsync(item => item.ProductAssetId == condition.ProductAssetId
                              && item.BlockingConditionId != condition.BlockingConditionId
                              && item.IsBlocking
                              && item.ResolvedAt == null,
                cancellationToken)
            .ConfigureAwait(false);

        if (!stillBlocked)
        {
            var asset = await context.ProductAssets
                .FirstOrDefaultAsync(item => item.ProductAssetId == condition.ProductAssetId, cancellationToken)
                .ConfigureAwait(false);

            if (asset is not null && asset.StatusCode == AssetStatusCodeCodes.Blocked)
            {
                asset.StatusCode = AssetStatusCodeCodes.InCustody;
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new BlockingConditionView(
            condition.BlockingConditionId,
            condition.ProductAssetId,
            condition.ResaleListingId,
            condition.ConditionTypeCode,
            condition.Description,
            condition.IsBlocking,
            condition.RaisedAt,
            condition.ResolvedAt);
    }

    public async Task<ListingCheckoutInfo?> GetCheckoutInfoAsync(
        Guid listingId,
        CancellationToken cancellationToken = default) =>
        await context.ResaleListings
            .AsNoTracking()
            .Where(listing => listing.ResaleListingId == listingId
                              && ListingStatusCodes.Live.Contains(listing.StatusCode))
            .Select(listing => new ListingCheckoutInfo(
                listing.ResaleListingId,
                listing.ProductAssetId,
                listing.ProductAsset!.ProductId,
                listing.SellerUserId,
                listing.ProductAsset!.Product!.Name,
                listing.StatusCode,
                listing.AskingPrice,
                listing.CurrencyCode))
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<TransferResult?> TransferOwnershipAsync(
        Guid buyerId,
        Guid listingId,
        Guid purchaseOrderId,
        CancellationToken cancellationToken = default)
    {
        var listing = await context.ResaleListings
            .AsNoTracking()
            .Include(item => item.ProductAsset)
            .FirstOrDefaultAsync(item => item.ResaleListingId == listingId, cancellationToken)
            .ConfigureAwait(false);

        if (listing is null)
        {
            return null;
        }

        if (listing.SellerUserId == buyerId)
        {
            throw new InvalidOperationException("The current owner cannot acquire the same product asset.");
        }

        // Eligible is a review result, not a published marketplace state. Only Active/Reserved
        // listings are publicly purchasable, and a paid order for this exact listing is mandatory.
        if (!ListingStatusCodes.Live.Contains(listing.StatusCode))
        {
            throw new InvalidOperationException("The listing is not published and available for ownership transfer.");
        }

        // Defence in depth: the order must be the listing's own order, for the listing's product,
        // at the listing's asking price. This blocks any future caller that sets Order.ResaleListingId
        // from client input from transferring an unrelated, cheaper purchase.
        var paidOrder = await context.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .FirstOrDefaultAsync(
                order => order.OrderId == purchaseOrderId
                         && order.UserId == buyerId
                         && order.ResaleListingId == listingId
                         && order.StatusCode == OrderStatusCodes.Paid,
                cancellationToken)
            .ConfigureAwait(false);

        if (paidOrder is null)
        {
            throw new InvalidOperationException("A paid order for this listing is required before ownership can transfer.");
        }

        var listingLine = paidOrder.Items.Count == 1 ? paidOrder.Items.First() : null;

        if (listingLine is null
            || listing.ProductAsset is null
            || listingLine.ProductId != listing.ProductAsset.ProductId
            || listingLine.Quantity != 1
            || listingLine.UnitPrice != listing.AskingPrice
            || paidOrder.TotalAmount != listing.AskingPrice
            || !string.Equals(paidOrder.CurrencyCode, listing.CurrencyCode, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The paid order does not match this listing's product and asking price; ownership cannot transfer.");
        }

        var previousTransfer = await context.OwnershipTransfers
            .AsNoTracking()
            .AnyAsync(
                transfer => transfer.ResaleListingId == listingId
                            && transfer.StatusCode == TransferStatusCodes.Completed,
                cancellationToken)
            .ConfigureAwait(false);

        if (previousTransfer)
        {
            throw new InvalidOperationException("This listing has already been transferred.");
        }

        var activePeriod = await context.OwnershipPeriods
            .FirstOrDefaultAsync(period => period.ProductAssetId == listing.ProductAssetId
                                           && period.StatusCode == OwnershipPeriodStatusCodes.Active
                                           && period.PeriodEndAt == null,
                cancellationToken)
            .ConfigureAwait(false);

        if (activePeriod is null || activePeriod.UserId != listing.SellerUserId)
        {
            throw new InvalidOperationException("The seller is not the validated current owner.");
        }

        var blocked = await context.BlockingConditions
            .AnyAsync(condition => condition.ProductAssetId == listing.ProductAssetId
                                   && condition.IsBlocking
                                   && condition.ResolvedAt == null,
                cancellationToken)
            .ConfigureAwait(false);

        if (blocked)
        {
            throw new InvalidOperationException("An active blocking condition prevents the transfer.");
        }

        // SQL Server connection resiliency is enabled, so a user-initiated transaction has to run
        // through the provider's execution strategy to remain retriable as a whole.
        var strategy = context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        var now = timeProvider.GetUtcNow();
        var previousStatus = listing.StatusCode;

        // Close the seller's period. Historical periods are retained, never deleted (BR-07).
        activePeriod.PeriodEndAt = now;
        activePeriod.StatusCode = OwnershipPeriodStatusCodes.Closed;

        var transfer = new OwnershipTransfer
        {
            ProductAssetId = listing.ProductAssetId,
            PriorOwnershipPeriodId = activePeriod.OwnershipPeriodId,
            NewOwnerUserId = buyerId,
            TransferredAt = now,
            StatusCode = TransferStatusCodes.Completed,
            ResaleListingId = listing.ResaleListingId,
            Notes = "Ownership transfer follows a completed second-life order. Payment is recorded on the order; delivery is not verified here."
        };

        var newPeriod = new OwnershipPeriod
        {
            ProductAssetId = listing.ProductAssetId,
            UserId = buyerId,
            PeriodStartAt = now,
            StatusCode = OwnershipPeriodStatusCodes.Active,
            OpeningTransferId = transfer.OwnershipTransferId
        };

        context.OwnershipTransfers.Add(transfer);
        context.OwnershipPeriods.Add(newPeriod);

        context.PriceRecords.Add(new PriceRecord
        {
            ResaleListingId = listing.ResaleListingId,
            PriceTypeCode = PriceRecordTypeCodes.Historical,
            Amount = listing.AskingPrice,
            CurrencyCode = listing.CurrencyCode,
            SourceReference = "second-life transfer",
            RecordedAt = now
        });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (!await ApplyStatusAsync(
                listingId,
                previousStatus,
                ListingStatusCodes.Sold,
                "Ownership transferred to a new owner.",
                buyerId,
                now,
                markSubmitted: false,
                markPublished: false,
                cancellationToken).ConfigureAwait(false))
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw new InvalidOperationException("The listing state changed before the transfer could be applied.");
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return new TransferResult(
            listing.ResaleListingId,
            listing.ProductAssetId,
            activePeriod.OwnershipPeriodId,
            newPeriod.OwnershipPeriodId,
            transfer.OwnershipTransferId,
            ListingStatusCodes.Sold,
            now,
            "Ownership transferred. The product asset identity and first acquisition date are unchanged; no payment, escrow, or delivery was recorded.");
        }).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ReviewQueueItem>> GetReviewQueueAsync(CancellationToken cancellationToken = default)
    {
        var reviewableStatuses = new[]
        {
            ListingStatusCodes.Submitted,
            ListingStatusCodes.InReview,
            ListingStatusCodes.Eligible
        };

        return await context.ResaleListings
            .AsNoTracking()
            .Where(listing => reviewableStatuses.Contains(listing.StatusCode))
            .OrderBy(listing => listing.UpdatedAt)
            .Select(listing => new ReviewQueueItem(
                new ListingSummary(
                    listing.ResaleListingId,
                    listing.ProductAssetId,
                    listing.ProductAsset!.Product!.Name,
                    listing.ProductAsset!.Product!.BrandReference,
                    listing.Title,
                    listing.AskingPrice,
                    listing.CurrencyCode,
                    listing.StatusCode,
                    listing.SellerConditionGradeCode,
                    listing.CreatedAt,
                    listing.PublishedAt,
                    listing.ProductAsset!.Product!.Images
                        .OrderBy(image => image.DisplayOrder)
                        .Select(image => new ProductImageSummary(
                            image.ProductImageId,
                            image.ImageUrl,
                            image.AltText,
                            image.Caption,
                            image.SourceReference,
                            image.LicenseCode,
                            image.IsIllustrative))
                        .ToList(),
                    listing.ProductAsset!.Product!.Category!.CategoryCode,
                    context.ConditionAssessments
                        .Where(assessment => assessment.ProductAssetId == listing.ProductAssetId && !assessment.IsSuperseded)
                        .OrderByDescending(assessment => assessment.AssessedAt)
                        .Select(assessment => assessment.GradeCode)
                        .FirstOrDefault(),
                    context.ListingEligibilityAssessments
                        .Where(assessment => assessment.ResaleListingId == listing.ResaleListingId)
                        .OrderByDescending(assessment => assessment.AssessedAt)
                        .Select(assessment => assessment.OutcomeCode)
                        .FirstOrDefault(),
                    context.EvidenceAssessments
                        .Any(assessment => assessment.EvidenceSubmission!.ResaleListingId == listing.ResaleListingId
                                           && !assessment.IsSuperseded
                                           && assessment.OutcomeCode == EvidenceAssessmentOutcomeCodes.Accepted)),
                context.EvidenceSubmissions.Count(submission => submission.ResaleListingId == listing.ResaleListingId),
                context.EvidenceAssessments.Count(assessment =>
                    assessment.EvidenceSubmission!.ResaleListingId == listing.ResaleListingId && !assessment.IsSuperseded),
                context.ListingEligibilityAssessments
                    .Where(assessment => assessment.ResaleListingId == listing.ResaleListingId)
                    .OrderByDescending(assessment => assessment.AssessedAt)
                    .Select(assessment => assessment.OutcomeCode)
                    .FirstOrDefault(),
                listing.UpdatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<EvidenceFileAccessResult> GetEvidenceFileAsync(
        Guid listingId,
        Guid evidenceItemId,
        Guid requesterId,
        bool isReviewer,
        CancellationToken cancellationToken = default)
    {
        var item = await context.EvidenceItems
            .AsNoTracking()
            .Where(evidence => evidence.EvidenceItemId == evidenceItemId
                               && evidence.EvidenceSubmission!.ResaleListingId == listingId)
            .Select(evidence => new
            {
                evidence.EvidenceItemId,
                evidence.StorageReference,
                evidence.FileName,
                evidence.ContentType,
                evidence.SizeBytes,
                evidence.Sha256,
                evidence.EvidenceSubmission!.SubmittedByUserId
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (item is null)
        {
            return new EvidenceFileAccessResult(null, "evidence_not_found");
        }

        if (!isReviewer && item.SubmittedByUserId != requesterId)
        {
            return new EvidenceFileAccessResult(null, "forbidden");
        }

        return new EvidenceFileAccessResult(
            new EvidenceFileReference(
                item.EvidenceItemId,
                item.StorageReference,
                item.FileName,
                item.ContentType ?? "application/octet-stream",
                item.SizeBytes,
                item.Sha256),
            null);
    }

    /// <summary>
    /// Applies a state transition as one guarded UPDATE. Returns false when the row is no longer in
    /// the expected state, which is reported to the caller as a conflict.
    /// </summary>
    /// <summary>
    /// Saves tracked changes, and on an optimistic-concurrency conflict refreshes the conflicting
    /// rows' original values once and retries. Returns false when the row no longer exists.
    /// </summary>
    private async Task<bool> SaveWithConcurrencyRetryAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateConcurrencyException exception)
        {
            foreach (var entry in exception.Entries)
            {
                var databaseValues = await entry.GetDatabaseValuesAsync(cancellationToken).ConfigureAwait(false);

                if (databaseValues is null)
                {
                    return false;
                }

                entry.OriginalValues.SetValues(databaseValues);
            }

            try
            {
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch (DbUpdateConcurrencyException)
            {
                return false;
            }
        }
    }

    private async Task<bool> ApplyStatusAsync(
        Guid listingId,
        string expectedStatus,
        string newStatus,
        string reason,
        Guid actorId,
        DateTimeOffset now,
        bool markSubmitted,
        bool markPublished,
        CancellationToken cancellationToken)
    {
        var affected = await context.ResaleListings
            .Where(listing => listing.ResaleListingId == listingId && listing.StatusCode == expectedStatus)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(listing => listing.StatusCode, newStatus)
                    .SetProperty(listing => listing.UpdatedAt, now)
                    .SetProperty(listing => listing.SubmittedAt, listing => markSubmitted ? now : listing.SubmittedAt)
                    .SetProperty(listing => listing.PublishedAt, listing => markPublished ? now : listing.PublishedAt),
                cancellationToken)
            .ConfigureAwait(false);

        if (affected == 0)
        {
            return false;
        }

        context.ListingStatusEvents.Add(new ListingStatusEvent
        {
            ResaleListingId = listingId,
            FromStatusCode = expectedStatus,
            ToStatusCode = newStatus,
            Reason = reason,
            ActorUserId = actorId,
            OccurredAt = now
        });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async Task<ResaleListing?> FindSellerListingAsync(Guid sellerId, Guid listingId, CancellationToken cancellationToken)
    {
        var listing = await context.ResaleListings
            .AsNoTracking()
            .Include(item => item.ProductAsset).ThenInclude(asset => asset!.Product)
            .FirstOrDefaultAsync(item => item.ResaleListingId == listingId, cancellationToken)
            .ConfigureAwait(false);

        return listing is not null && listing.SellerUserId == sellerId ? listing : null;
    }

    private static ListingSummary WithStatus(
        ResaleListing listing,
        string status,
        DateTimeOffset? submittedAt = null,
        DateTimeOffset? publishedAt = null,
        decimal? askingPrice = null) => new(
        listing.ResaleListingId,
        listing.ProductAssetId,
        listing.ProductAsset?.Product?.Name ?? string.Empty,
        listing.ProductAsset?.Product?.BrandReference ?? string.Empty,
        listing.Title,
        askingPrice ?? listing.AskingPrice,
        listing.CurrencyCode,
        status,
        listing.SellerConditionGradeCode,
        listing.CreatedAt,
        publishedAt ?? listing.PublishedAt,
        listing.ProductAsset?.Product?.Images
            .OrderBy(image => image.DisplayOrder)
            .Select(image => new ProductImageSummary(
                image.ProductImageId,
                image.ImageUrl,
                image.AltText,
                image.Caption,
                image.SourceReference,
                image.LicenseCode,
                image.IsIllustrative))
            .ToList() ?? []);
}

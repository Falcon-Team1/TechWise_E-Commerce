using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TechWise.Domain.Access;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Identity;

namespace TechWise.Infrastructure.Persistence;

/// <summary>
/// Coherent, persisted demo domain data for the second-life marketplace and verified reviews.
/// <para>
/// This is not fixture data and not a frontend array: every card, review, ownership period, price
/// point, evidence row, condition record, eligibility decision, and lifecycle event below is written
/// to the database through the same entities the application reads. The seeder is idempotent because
/// every identifier is derived from a stable key, and it discovers catalogue products from the
/// database instead of assuming a fixed count.
/// </para>
/// <para>
/// Demo accounts use the password <c>Demo1234!</c> and are only created by the explicit
/// <c>--seed</c> command. A production deployment must not run that command with demo data.
/// </para>
/// </summary>
public static class DemoMarketplaceSeeder
{
    public const string DemoPassword = "Demo1234!";

    private static readonly (string Email, string DisplayName)[] DemoUsers =
    [
        ("layla.hassan@demo.techwise.dev", "Layla Hassan"),
        ("omar.saleh@demo.techwise.dev", "Omar Saleh"),
        ("nour.adel@demo.techwise.dev", "Nour Adel"),
        ("mariam.fathy@demo.techwise.dev", "Mariam Fathy"),
        ("reviewer@demo.techwise.dev", "Karim Mostafa")
    ];

    private static readonly string[] ReviewTitles =
    [
        "Solid after months of daily use",
        "Good value for what I paid",
        "Does exactly what I needed",
        "A few compromises, still worth it",
        "Reliable and easy to live with"
    ];

    private static readonly string[] ReviewBodies =
    [
        "I have used this for a few months now and it has held up well. Setup was straightforward and the build feels sturdy. The platform recorded my ownership, so this review is attached to a real purchased asset.",
        "The specification matched what was described on the product page. Battery life is close to the recorded figure in normal use, and I have not needed support. I would buy this configuration again.",
        "It is not perfect, but the trade-offs are predictable. Performance is good for everyday work and the price felt fair at the time. I recorded the condition honestly when I registered the asset.",
        "I bought this through the platform and have used it regularly since. Everything important works, and the small cosmetic marks were already visible in the product images. Delivery was on time.",
        "A dependable product with no surprises. I compared it with two alternatives before buying, and the recorded facts helped me choose. I would recommend it to someone with the same needs."
    ];

    private static readonly string[] ConditionStatements =
    [
        "Light use at a desk. No drops, no repairs, and all original accessories are included.",
        "Used daily for about a year. Minor cosmetic wear on the edges, screen and battery are healthy.",
        "Kept in a case and cleaned regularly. A small scuff on the back, otherwise excellent.",
        "Normal signs of use. Everything works, but the battery has lost some capacity."
    ];

    /// <summary>
    /// Seeds demo users, reviews for every catalogue product, and a representative marketplace
    /// lifecycle. Called only from <c>--seed</c> after reference data and the catalogue import.
    /// </summary>
    public static async Task<DemoSeedResult> SeedAsync(
        TechWiseDbContext context,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var products = await context.Products
            .AsNoTracking()
            .Include(product => product.Category)
            .Where(product => product.StatusCode == ProductStatusCodeCodes.Published)
            .OrderBy(product => product.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (products.Count == 0)
        {
            return new DemoSeedResult(0, 0, 0, 0, "No published products found; demo data was not seeded.");
        }

        var users = await EnsureUsersAsync(context, now, cancellationToken).ConfigureAwait(false);
        var sellers = users.Where(user => user.Email != "reviewer@demo.techwise.dev").ToList();
        var reviewer = users.Single(user => user.Email == "reviewer@demo.techwise.dev");

        var existingAssetIds = await LoadIdsAsync(context.ProductAssets.Select(item => item.ProductAssetId), cancellationToken)
            .ConfigureAwait(false);
        var existingPurchaseIds = await LoadIdsAsync(context.Purchases.Select(item => item.PurchaseId), cancellationToken)
            .ConfigureAwait(false);
        var existingPeriodIds = await LoadIdsAsync(context.OwnershipPeriods.Select(item => item.OwnershipPeriodId), cancellationToken)
            .ConfigureAwait(false);
        var existingTransferIds = await LoadIdsAsync(context.OwnershipTransfers.Select(item => item.OwnershipTransferId), cancellationToken)
            .ConfigureAwait(false);
        var existingReviewIds = await LoadIdsAsync(context.Reviews.Select(item => item.ReviewId), cancellationToken)
            .ConfigureAwait(false);
        var existingListingIds = await LoadIdsAsync(context.ResaleListings.Select(item => item.ResaleListingId), cancellationToken)
            .ConfigureAwait(false);
        var existingStatusEventIds = await LoadIdsAsync(context.ListingStatusEvents.Select(item => item.ListingStatusEventId), cancellationToken)
            .ConfigureAwait(false);
        var existingPriceIds = await LoadIdsAsync(context.PriceRecords.Select(item => item.PriceRecordId), cancellationToken)
            .ConfigureAwait(false);
        var existingClaimIds = await LoadIdsAsync(context.ConditionClaims.Select(item => item.ConditionClaimId), cancellationToken)
            .ConfigureAwait(false);
        var existingAssessmentIds = await LoadIdsAsync(context.ConditionAssessments.Select(item => item.ConditionAssessmentId), cancellationToken)
            .ConfigureAwait(false);
        var existingEvidenceIds = await LoadIdsAsync(context.EvidenceSubmissions.Select(item => item.EvidenceSubmissionId), cancellationToken)
            .ConfigureAwait(false);
        var existingEvidenceAssessmentIds = await LoadIdsAsync(context.EvidenceAssessments.Select(item => item.EvidenceAssessmentId), cancellationToken)
            .ConfigureAwait(false);
        var existingValidationIds = await LoadIdsAsync(context.OwnershipValidations.Select(item => item.OwnershipValidationId), cancellationToken)
            .ConfigureAwait(false);
        var existingEligibilityIds = await LoadIdsAsync(context.ListingEligibilityAssessments.Select(item => item.ListingEligibilityAssessmentId), cancellationToken)
            .ConfigureAwait(false);
        var existingBlockingIds = await LoadIdsAsync(context.BlockingConditions.Select(item => item.BlockingConditionId), cancellationToken)
            .ConfigureAwait(false);
        var existingUsageIds = await LoadIdsAsync(context.UsageRecords.Select(item => item.UsageRecordId), cancellationToken)
            .ConfigureAwait(false);
        var existingIdentifierIds = await LoadIdsAsync(context.ProductAssetIdentifiers.Select(item => item.ProductAssetIdentifierId), cancellationToken)
            .ConfigureAwait(false);

        var requirementLookup = await context.EvidenceRequirements
            .AsNoTracking()
            .Where(requirement => requirement.PurposeCode == EvidencePurposeCodes.ListingEligibility)
            .ToDictionaryAsync(
                requirement => (requirement.PrimaryCategoryId, requirement.EvidenceTypeCode),
                requirement => requirement.EvidenceRequirementId,
                cancellationToken)
            .ConfigureAwait(false);

        var addedReviews = 0;
        var addedListings = 0;
        var assets = new Dictionary<(Guid ProductId, Guid UserId), Guid>();

        // ------------------------------------------------------------------ reviews
        // Three persisted reviews per catalogue product from different demo owners. Each review is
        // backed by its own product asset and open ownership period, so the verified badge is real.
        for (var productIndex = 0; productIndex < products.Count; productIndex++)
        {
            var product = products[productIndex];
            var reviewCount = productIndex % 5 == 4 ? 2 : 3;

            for (var reviewIndex = 0; reviewIndex < reviewCount; reviewIndex++)
            {
                var owner = sellers[(productIndex + reviewIndex) % sellers.Count];
                var assetKey = $"review:{product.ProductId:N}:{owner.UserId:N}";
                var assetId = await EnsureAssetAsync(
                        context,
                        product,
                        owner,
                        assetKey,
                        now.AddDays(-(220 + (productIndex * 7) + reviewIndex * 23)),
                        existingAssetIds,
                        existingPurchaseIds,
                        existingPeriodIds,
                        cancellationToken)
                    .ConfigureAwait(false);

                assets[(product.ProductId, owner.UserId)] = assetId;

                var reviewId = StableId("review", assetKey);
                if (!existingReviewIds.Add(reviewId))
                {
                    continue;
                }

                context.Reviews.Add(new Review
                {
                    ReviewId = reviewId,
                    ProductId = product.ProductId,
                    ProductAssetId = assetId,
                    AuthorUserId = owner.UserId,
                    Rating = 5 - ((productIndex + reviewIndex) % 3 == 2 ? 1 : 0),
                    Title = ReviewTitles[(productIndex + reviewIndex) % ReviewTitles.Length],
                    Body = ReviewBodies[(productIndex + reviewIndex) % ReviewBodies.Length],
                    IsVerifiedOwnership = true,
                    CreatedAt = now.AddDays(-(30 + productIndex + reviewIndex * 11))
                });

                addedReviews++;
            }
        }

        // -------------------------------------------------- marketplace listings
        // A mix of live, reviewer-queued, and rejected listings. Only Active/Reserved are public, so
        // the market shows real published assets while the reviewer queue has work to do.
        var plans = new (string Status, decimal PriceFactor, string ConditionGrade, bool AcceptedEvidence)[]
        {
            (ListingStatusCodes.Active, 0.68m, ConditionGradeCodes.VeryGood, true),
            (ListingStatusCodes.Active, 0.72m, ConditionGradeCodes.Excellent, true),
            (ListingStatusCodes.Reserved, 0.75m, ConditionGradeCodes.Good, true),
            (ListingStatusCodes.Active, 0.62m, ConditionGradeCodes.VeryGood, true),
            (ListingStatusCodes.Active, 0.70m, ConditionGradeCodes.Good, true),
            (ListingStatusCodes.Active, 0.65m, ConditionGradeCodes.VeryGood, true),
            (ListingStatusCodes.Eligible, 0.71m, ConditionGradeCodes.Excellent, true),
            (ListingStatusCodes.Submitted, 0.66m, ConditionGradeCodes.Good, false),
            (ListingStatusCodes.InReview, 0.64m, ConditionGradeCodes.Fair, false),
            (ListingStatusCodes.Rejected, 0.55m, ConditionGradeCodes.Fair, false)
        };

        for (var index = 0; index < plans.Length && index < products.Count; index++)
        {
            var product = products[index];
            var plan = plans[index];
            var seller = sellers[index % sellers.Count];
            var assetKey = $"listing:{product.ProductId:N}";
            var assetId = await EnsureAssetAsync(
                    context,
                    product,
                    seller,
                    assetKey,
                    now.AddDays(-(160 + index * 9)),
                    existingAssetIds,
                    existingPurchaseIds,
                    existingPeriodIds,
                    cancellationToken)
                .ConfigureAwait(false);

            assets[(product.ProductId, seller.UserId)] = assetId;

            var reference = product.ReferencePrice ?? 18_000m;
            var askingPrice = RoundPrice(reference * plan.PriceFactor);
            var listingId = StableId("listing", product.ProductId.ToString("N"));
            var createdAt = now.AddDays(-(26 + index * 3));
            var submittedAt = createdAt.AddDays(2);
            var reviewedAt = createdAt.AddDays(4);
            var publishedAt = plan.Status is ListingStatusCodes.Active or ListingStatusCodes.Reserved
                ? createdAt.AddDays(5)
                : (DateTimeOffset?)null;
            var updatedAt = plan.Status switch
            {
                ListingStatusCodes.Reserved => createdAt.AddDays(9),
                ListingStatusCodes.Rejected => reviewedAt.AddDays(1),
                _ when publishedAt is not null => publishedAt.Value,
                _ => reviewedAt
            };

            if (existingListingIds.Add(listingId))
            {
                var listing = new ResaleListing
                {
                    ResaleListingId = listingId,
                    ProductAssetId = assetId,
                    SellerUserId = seller.UserId,
                    StatusCode = plan.Status,
                    Title = $"{product.Name} — {ReadableCondition(plan.ConditionGrade)}",
                    Description =
                        $"Second-life {product.Name} owned by a verified platform buyer. The seller reports "
                        + $"{ReadableCondition(plan.ConditionGrade).ToLowerInvariant()} condition. "
                        + "Evidence is submitted for review; no physical inspection is claimed unless a platform assessment exists.",
                    AskingPrice = askingPrice,
                    CurrencyCode = product.CurrencyCode,
                    SellerConditionGradeCode = plan.ConditionGrade,
                    CreatedAt = createdAt,
                    UpdatedAt = updatedAt,
                    SubmittedAt = submittedAt,
                    PublishedAt = publishedAt
                };

                context.ResaleListings.Add(listing);
                addedListings++;

                AddStatusEvent(context, existingStatusEventIds, listingId, ListingStatusCodes.Draft, ListingStatusCodes.Draft, "Listing created as a draft.", seller.UserId, createdAt);
                AddStatusEvent(context, existingStatusEventIds, listingId, ListingStatusCodes.Draft, ListingStatusCodes.Submitted, "Submitted for eligibility review.", seller.UserId, submittedAt);

                if (plan.Status is ListingStatusCodes.InReview or ListingStatusCodes.Eligible or ListingStatusCodes.Active or ListingStatusCodes.Reserved or ListingStatusCodes.Rejected)
                {
                    AddStatusEvent(context, existingStatusEventIds, listingId, ListingStatusCodes.Submitted, ListingStatusCodes.InReview, "Evidence submitted for assessment.", seller.UserId, submittedAt.AddHours(6));
                }

                if (plan.Status is ListingStatusCodes.Eligible or ListingStatusCodes.Active or ListingStatusCodes.Reserved)
                {
                    AddStatusEvent(context, existingStatusEventIds, listingId, ListingStatusCodes.InReview, ListingStatusCodes.Eligible, "All eligibility requirements are satisfied.", reviewer.UserId, reviewedAt);
                }

                if (plan.Status is ListingStatusCodes.Active or ListingStatusCodes.Reserved)
                {
                    AddStatusEvent(context, existingStatusEventIds, listingId, ListingStatusCodes.Eligible, ListingStatusCodes.Active, "Listing published to the second-life marketplace.", seller.UserId, publishedAt!.Value);
                }

                if (plan.Status == ListingStatusCodes.Reserved)
                {
                    AddStatusEvent(context, existingStatusEventIds, listingId, ListingStatusCodes.Active, ListingStatusCodes.Reserved, "Reserved for a buyer completing checkout.", seller.UserId, updatedAt);
                }

                if (plan.Status == ListingStatusCodes.Rejected)
                {
                    AddStatusEvent(context, existingStatusEventIds, listingId, ListingStatusCodes.InReview, ListingStatusCodes.Rejected, "An active dispute prevents eligibility.", reviewer.UserId, updatedAt);
                }

                // A small proportional premium reads as a realistic earlier asking price at any
                // catalogue price point, unlike a fixed absolute uplift on cheap accessories.
                AddPriceRecord(context, existingPriceIds, listingId, PriceRecordTypeCodes.Asking, RoundPrice(askingPrice * 1.15m + 10m), product.CurrencyCode, "initial seller asking price", createdAt);
                AddPriceRecord(context, existingPriceIds, listingId, PriceRecordTypeCodes.Asking, askingPrice, product.CurrencyCode, "current seller asking price", updatedAt);

                AddConditionClaim(context, existingClaimIds, assetId, seller.UserId, plan.ConditionGrade, ConditionStatements[index % ConditionStatements.Length], createdAt.AddDays(-1));

                if (plan.Status != ListingStatusCodes.Submitted && plan.Status != ListingStatusCodes.InReview)
                {
                    AddConditionAssessment(
                        context,
                        existingAssessmentIds,
                        assetId,
                        reviewer.UserId,
                        plan.Status == ListingStatusCodes.Rejected ? ConditionGradeCodes.Fair : plan.ConditionGrade,
                        plan.Status == ListingStatusCodes.Rejected
                            ? "Recorded from the submitted evidence. A separate open dispute prevents eligibility."
                            : "Recorded from the submitted evidence. No physical inspection is implied.",
                        reviewedAt);
                }

                if (plan.Status is ListingStatusCodes.Active or ListingStatusCodes.Reserved or ListingStatusCodes.Eligible or ListingStatusCodes.InReview or ListingStatusCodes.Rejected)
                {
                    var evidenceSubmissionId = StableId("evidence", listingId.ToString("N"));
                    if (existingEvidenceIds.Add(evidenceSubmissionId))
                    {
                        var submission = new EvidenceSubmission
                        {
                            EvidenceSubmissionId = evidenceSubmissionId,
                            ProductAssetId = assetId,
                            ResaleListingId = listingId,
                            SubmittedByUserId = seller.UserId,
                            PurposeCode = EvidencePurposeCodes.ListingEligibility,
                            ReviewStatusCode = plan.AcceptedEvidence
                                ? EvidenceAssessmentOutcomeCodes.Accepted
                                : plan.Status == ListingStatusCodes.Rejected
                                    ? EvidenceAssessmentOutcomeCodes.Insufficient
                                    : "Submitted",
                            Note = "Receipt for the original platform purchase, uploaded by the seller.",
                            SubmittedAt = submittedAt.AddHours(6)
                        };

                        submission.Items.Add(new EvidenceItem
                        {
                            EvidenceItemId = StableId("evidence-item", listingId.ToString("N")),
                            EvidenceSubmissionId = evidenceSubmissionId,
                            EvidenceTypeCode = EvidenceTypeCodes.Receipt,
                            FileName = $"receipt-{product.ModelNumber}-{index + 1}.pdf".Replace(' ', '-'),
                            ContentType = "application/pdf",
                            SizeBytes = 148_000 + index * 1_200,
                            StorageReference = $"demo://evidence/{listingId:N}/receipt.pdf",
                            Sha256 = "demo-seed-not-a-real-file-hash",
                            UploadedAt = submittedAt.AddHours(6)
                        });

                        if (requirementLookup.TryGetValue((product.CategoryId, EvidenceTypeCodes.Receipt), out var requirementId))
                        {
                            submission.RequirementLinks.Add(new SubmissionRequirementLink
                            {
                                EvidenceSubmissionId = evidenceSubmissionId,
                                EvidenceRequirementId = requirementId
                            });
                        }

                        context.EvidenceSubmissions.Add(submission);

                        if (plan.AcceptedEvidence || plan.Status == ListingStatusCodes.Rejected)
                        {
                            var evidenceAssessmentId = StableId("evidence-assessment", listingId.ToString("N"));
                            if (existingEvidenceAssessmentIds.Add(evidenceAssessmentId))
                            {
                                context.EvidenceAssessments.Add(new EvidenceAssessment
                                {
                                    EvidenceAssessmentId = evidenceAssessmentId,
                                    EvidenceSubmissionId = evidenceSubmissionId,
                                    AssessedByUserId = reviewer.UserId,
                                    OutcomeCode = plan.AcceptedEvidence
                                        ? EvidenceAssessmentOutcomeCodes.Accepted
                                        : EvidenceAssessmentOutcomeCodes.Insufficient,
                                    ConfidenceLevelCode = plan.AcceptedEvidence ? ConfidenceLevelCodes.Medium : ConfidenceLevelCodes.Low,
                                    Detail = plan.AcceptedEvidence
                                        ? "Receipt matches the platform purchase record. No physical inspection is implied."
                                        : "The uploaded receipt could not be reconciled with the platform purchase record.",
                                    AssessedAt = reviewedAt
                                });
                            }
                        }
                    }
                }

                if (plan.Status is ListingStatusCodes.Active or ListingStatusCodes.Reserved or ListingStatusCodes.Eligible or ListingStatusCodes.Rejected)
                {
                    var validationId = StableId("validation", assetId.ToString("N"));
                    if (existingValidationIds.Add(validationId))
                    {
                        context.OwnershipValidations.Add(new OwnershipValidation
                        {
                            OwnershipValidationId = validationId,
                            ProductAssetId = assetId,
                            ValidatedByUserId = reviewer.UserId,
                            OutcomeCode = EligibilityOutcomeCodes.Eligible,
                            Detail = "Deterministic ownership and platform-origin check performed during listing eligibility.",
                            ValidatedAt = reviewedAt
                        });
                    }

                    var eligibilityId = StableId("eligibility", listingId.ToString("N"));
                    if (existingEligibilityIds.Add(eligibilityId))
                    {
                        var eligible = plan.Status != ListingStatusCodes.Rejected;
                        var eligibility = new ListingEligibilityAssessment
                        {
                            ListingEligibilityAssessmentId = eligibilityId,
                            ResaleListingId = listingId,
                            ProductAssetId = assetId,
                            OutcomeCode = eligible ? EligibilityOutcomeCodes.Eligible : EligibilityOutcomeCodes.Ineligible,
                            Detail = eligible
                                ? "All eligibility requirements are satisfied. Submitting a listing does not itself prove eligibility; this assessment does."
                                : "Listing is not eligible: an active blocking condition or dispute exists on the asset.",
                            AssessedByUserId = reviewer.UserId,
                            AssessedAt = reviewedAt
                        };

                        eligibility.OwnershipBasis.Add(new EligibilityOwnershipBasis
                        {
                            ListingEligibilityAssessmentId = eligibilityId,
                            OwnershipValidationId = validationId
                        });

                        var evidenceAssessmentId = StableId("evidence-assessment", listingId.ToString("N"));
                        if (eligible && existingEvidenceAssessmentIds.Contains(evidenceAssessmentId))
                        {
                            eligibility.EvidenceBasis.Add(new EligibilityEvidenceBasis
                            {
                                ListingEligibilityAssessmentId = eligibilityId,
                                EvidenceAssessmentId = evidenceAssessmentId
                            });
                        }

                        var conditionAssessmentId = StableId("condition-assessment", assetId.ToString("N"));
                        if (existingAssessmentIds.Contains(conditionAssessmentId))
                        {
                            eligibility.ConditionBasis.Add(new EligibilityConditionBasis
                            {
                                ListingEligibilityAssessmentId = eligibilityId,
                                ConditionAssessmentId = conditionAssessmentId
                            });
                        }

                        context.ListingEligibilityAssessments.Add(eligibility);
                    }
                }

                if (plan.Status == ListingStatusCodes.Rejected)
                {
                    var blockingId = StableId("blocking", assetId.ToString("N"));
                    if (existingBlockingIds.Add(blockingId))
                    {
                        context.BlockingConditions.Add(new BlockingCondition
                        {
                            BlockingConditionId = blockingId,
                            ProductAssetId = assetId,
                            ResaleListingId = listingId,
                            ConditionTypeCode = "Dispute",
                            Description = "Buyer dispute: the reported battery health does not match the diagnostic evidence.",
                            IsBlocking = true,
                            RaisedAt = reviewedAt.AddHours(4),
                            RaisedByUserId = reviewer.UserId
                        });
                    }
                }

                AddUsage(context, existingUsageIds, assetId, "battery_cycles", 120 + index * 17, "cycles", "Recorded from the device's own counter.", createdAt.AddDays(10));
                AddUsage(context, existingUsageIds, assetId, "hours_used", 240 + index * 35, "h", "Approximate active hours reported by the owner.", createdAt.AddDays(10));
            }

            AddIdentifier(context, existingIdentifierIds, assetId, "Serial", $"TW-{product.ModelNumber}-{index + 1:0000}".Replace(' ', '-'), createdAt);
        }

        // --------------------------------------------- completed resale lifecycle
        // One asset has already changed hands. The product identity, first acquisition date, usage,
        // and reviews survive; the prior owner is masked everywhere the current owner reads.
        if (products.Count > 11)
        {
            var product = products[11];
            var priorOwner = sellers[1 % sellers.Count];
            var currentOwner = sellers[2 % sellers.Count];
            var assetId = StableId("asset", $"transferred:{product.ProductId:N}");
            var registeredAt = now.AddDays(-540);
            var transferAt = now.AddDays(-120);
            var soldListingId = StableId("listing", $"sold:{product.ProductId:N}");

            if (existingAssetIds.Add(assetId))
            {
                context.ProductAssets.Add(new ProductAsset
                {
                    ProductAssetId = assetId,
                    ProductId = product.ProductId,
                    StatusCode = AssetStatusCodeCodes.InCustody,
                    FirstAcquiredAt = registeredAt,
                    RegisteredAt = registeredAt,
                    ConditionGradeCode = ConditionGradeCodes.VeryGood
                });
            }

            var purchaseId = StableId("purchase", assetId.ToString("N"));
            if (existingPurchaseIds.Add(purchaseId))
            {
                context.Purchases.Add(new Purchase
                {
                    PurchaseId = purchaseId,
                    ProductAssetId = assetId,
                    PurchaserUserId = priorOwner.UserId,
                    AcquisitionChannelCode = AcquisitionChannelCodes.Platform,
                    ExternalOrderReference = $"DEMO-ORDER-{product.ModelNumber}".Replace(' ', '-'),
                    Amount = product.ReferencePrice,
                    CurrencyCode = product.CurrencyCode,
                    PurchasedAt = registeredAt
                });
            }

            var priorPeriodId = StableId("period", $"{assetId:N}:prior");
            if (existingPeriodIds.Add(priorPeriodId))
            {
                context.OwnershipPeriods.Add(new OwnershipPeriod
                {
                    OwnershipPeriodId = priorPeriodId,
                    ProductAssetId = assetId,
                    UserId = priorOwner.UserId,
                    PeriodStartAt = registeredAt,
                    PeriodEndAt = transferAt,
                    StatusCode = OwnershipPeriodStatusCodes.Closed,
                    OriginatingPurchaseId = purchaseId
                });
            }

            var transferId = StableId("transfer", assetId.ToString("N"));
            if (existingTransferIds.Add(transferId))
            {
                context.OwnershipTransfers.Add(new OwnershipTransfer
                {
                    OwnershipTransferId = transferId,
                    ProductAssetId = assetId,
                    PriorOwnershipPeriodId = priorPeriodId,
                    NewOwnerUserId = currentOwner.UserId,
                    TransferredAt = transferAt,
                    StatusCode = TransferStatusCodes.Completed,
                    ResaleListingId = soldListingId,
                    Notes = "Ownership transferred after a completed second-life order. Payment is recorded on the order; delivery is not verified here."
                });
            }

            var currentPeriodId = StableId("period", $"{assetId:N}:current");
            if (existingPeriodIds.Add(currentPeriodId))
            {
                context.OwnershipPeriods.Add(new OwnershipPeriod
                {
                    OwnershipPeriodId = currentPeriodId,
                    ProductAssetId = assetId,
                    UserId = currentOwner.UserId,
                    PeriodStartAt = transferAt,
                    StatusCode = OwnershipPeriodStatusCodes.Active,
                    OpeningTransferId = transferId
                });
            }

            if (existingListingIds.Add(soldListingId))
            {
                var soldPrice = RoundPrice((product.ReferencePrice ?? 18_000m) * 0.58m);
                context.ResaleListings.Add(new ResaleListing
                {
                    ResaleListingId = soldListingId,
                    ProductAssetId = assetId,
                    SellerUserId = priorOwner.UserId,
                    StatusCode = ListingStatusCodes.Sold,
                    Title = $"{product.BrandReference} {product.Name} — previously resold",
                    Description = "This listing completed a second-life transfer. The asset identity and history are retained.",
                    AskingPrice = soldPrice,
                    CurrencyCode = product.CurrencyCode,
                    SellerConditionGradeCode = ConditionGradeCodes.Good,
                    CreatedAt = transferAt.AddDays(-18),
                    UpdatedAt = transferAt,
                    SubmittedAt = transferAt.AddDays(-16),
                    PublishedAt = transferAt.AddDays(-14)
                });

                AddStatusEvent(context, existingStatusEventIds, soldListingId, ListingStatusCodes.Draft, ListingStatusCodes.Submitted, "Submitted for eligibility review.", priorOwner.UserId, transferAt.AddDays(-16));
                AddStatusEvent(context, existingStatusEventIds, soldListingId, ListingStatusCodes.Submitted, ListingStatusCodes.InReview, "Evidence submitted for assessment.", priorOwner.UserId, transferAt.AddDays(-15));
                AddStatusEvent(context, existingStatusEventIds, soldListingId, ListingStatusCodes.InReview, ListingStatusCodes.Eligible, "All eligibility requirements are satisfied.", reviewer.UserId, transferAt.AddDays(-14));
                AddStatusEvent(context, existingStatusEventIds, soldListingId, ListingStatusCodes.Eligible, ListingStatusCodes.Active, "Listing published to the second-life marketplace.", priorOwner.UserId, transferAt.AddDays(-14));
                AddStatusEvent(context, existingStatusEventIds, soldListingId, ListingStatusCodes.Active, ListingStatusCodes.Sold, "Ownership transferred to a new owner.", currentOwner.UserId, transferAt);

                AddPriceRecord(context, existingPriceIds, soldListingId, PriceRecordTypeCodes.Asking, soldPrice, product.CurrencyCode, "seller asking price", transferAt.AddDays(-18));
                AddPriceRecord(context, existingPriceIds, soldListingId, PriceRecordTypeCodes.Historical, soldPrice, product.CurrencyCode, "second-life transfer", transferAt);

                AddConditionClaim(context, existingClaimIds, assetId, priorOwner.UserId, ConditionGradeCodes.Good, "Used carefully; small cosmetic marks, fully functional.", transferAt.AddDays(-19));
                AddConditionAssessment(context, existingAssessmentIds, assetId, reviewer.UserId, ConditionGradeCodes.VeryGood, "Recorded from the submitted evidence before the completed transfer.", transferAt.AddDays(-14));

                AddUsage(context, existingUsageIds, assetId, "battery_cycles", 210, "cycles", "Recorded before the ownership transfer.", transferAt.AddDays(-30));
                AddIdentifier(context, existingIdentifierIds, assetId, "Serial", $"TW-{product.ModelNumber}-TRANSFER".Replace(' ', '-'), registeredAt);
            }
        }

        // One market-reference price per product gives the price history a product-level baseline.
        foreach (var product in products)
        {
            var priceId = StableId("price-reference", product.ProductId.ToString("N"));
            if (existingPriceIds.Add(priceId))
            {
                context.PriceRecords.Add(new PriceRecord
                {
                    PriceRecordId = priceId,
                    ProductId = product.ProductId,
                    PriceTypeCode = PriceRecordTypeCodes.MarketReference,
                    Amount = RoundPrice((product.ReferencePrice ?? 18_000m) * 0.82m),
                    CurrencyCode = product.CurrencyCode,
                    SourceReference = "seeded market reference for the catalogue product",
                    RecordedAt = now.AddDays(-45)
                });
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var newAssetCount = context.ChangeTracker.Entries<ProductAsset>()
            .Count(entry => entry.State == EntityState.Added);

        return new DemoSeedResult(
            users.Count,
            addedReviews,
            addedListings,
            newAssetCount,
            $"Seeded demo marketplace data for {products.Count} catalogue product(s).");
    }

    private static async Task<List<DemoUser>> EnsureUsersAsync(
        TechWiseDbContext context,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var roles = await context.Roles
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Role EnsureRole(string code)
        {
            var role = roles.FirstOrDefault(item => item.RoleCode == code);

            if (role is null)
            {
                role = new Role { RoleCode = code, DisplayName = code, Description = $"Confirmed TechWise role: {code}." };
                context.Roles.Add(role);
                roles.Add(role);
            }

            return role;
        }

        var customerRole = EnsureRole(AccessRole.Customer);
        var sellerRole = EnsureRole(AccessRole.Seller);
        var reviewerRole = EnsureRole(AccessRole.Reviewer);

        var existingUsers = await context.Users
            .Include(user => user.RoleAssignments)
            .Where(user => DemoUsers.Select(item => item.Email).Contains(user.ContactEmail))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var result = new List<DemoUser>();

        foreach (var (email, displayName) in DemoUsers)
        {
            var user = existingUsers.FirstOrDefault(item => item.ContactEmail == email);

            if (user is null)
            {
                user = new User
                {
                    UserId = StableId("user", email),
                    ContactEmail = email,
                    DisplayName = displayName,
                    PasswordHash = Pbkdf2PasswordHasher.Hash(DemoPassword),
                    AccountStatusCode = AccountStatusCodes.Active,
                    CreatedAt = now.AddDays(-600)
                };

                context.Users.Add(user);
            }

            var grants = user.RoleAssignments
                .Where(assignment => assignment.EndedAt is null)
                .Select(assignment => assignment.RoleId)
                .ToHashSet();

            foreach (var role in email.StartsWith("reviewer@", StringComparison.Ordinal)
                         ? new[] { customerRole, reviewerRole }
                         : new[] { customerRole, sellerRole })
            {
                if (grants.Contains(role.RoleId))
                {
                    continue;
                }

                var assignment = new UserRoleAssignment
                {
                    UserRoleAssignmentId = StableId("role", $"{email}:{role.RoleCode}"),
                    UserId = user.UserId,
                    RoleId = role.RoleId,
                    AssignedAt = now.AddDays(-600)
                };

                user.RoleAssignments.Add(assignment);
                context.UserRoleAssignments.Add(assignment);
            }

            result.Add(new DemoUser(email, user.UserId));
        }

        return result;
    }

    private static async Task<Guid> EnsureAssetAsync(
        TechWiseDbContext context,
        Product product,
        DemoUser owner,
        string key,
        DateTimeOffset acquiredAt,
        HashSet<Guid> existingAssetIds,
        HashSet<Guid> existingPurchaseIds,
        HashSet<Guid> existingPeriodIds,
        CancellationToken cancellationToken)
    {
        var assetId = StableId("asset", key);

        if (existingAssetIds.Add(assetId))
        {
            context.ProductAssets.Add(new ProductAsset
            {
                ProductAssetId = assetId,
                ProductId = product.ProductId,
                StatusCode = AssetStatusCodeCodes.InCustody,
                FirstAcquiredAt = acquiredAt,
                RegisteredAt = acquiredAt,
                ConditionGradeCode = ConditionGradeCodes.NotAssessed
            });
        }

        var purchaseId = StableId("purchase", key);

        if (existingPurchaseIds.Add(purchaseId))
        {
            context.Purchases.Add(new Purchase
            {
                PurchaseId = purchaseId,
                ProductAssetId = assetId,
                PurchaserUserId = owner.UserId,
                AcquisitionChannelCode = AcquisitionChannelCodes.Platform,
                ExternalOrderReference = $"DEMO-ORDER-{StableId("order", key):N}".ToUpperInvariant(),
                Amount = product.ReferencePrice,
                CurrencyCode = product.CurrencyCode,
                PurchasedAt = acquiredAt
            });
        }

        var periodId = StableId("period", key);

        if (existingPeriodIds.Add(periodId))
        {
            context.OwnershipPeriods.Add(new OwnershipPeriod
            {
                OwnershipPeriodId = periodId,
                ProductAssetId = assetId,
                UserId = owner.UserId,
                PeriodStartAt = acquiredAt,
                StatusCode = OwnershipPeriodStatusCodes.Active,
                OriginatingPurchaseId = purchaseId
            });
        }

        await Task.CompletedTask.ConfigureAwait(false);
        return assetId;
    }

    private static void AddStatusEvent(
        TechWiseDbContext context,
        HashSet<Guid> existing,
        Guid listingId,
        string from,
        string to,
        string reason,
        Guid actorId,
        DateTimeOffset occurredAt)
    {
        var eventId = StableId("status", $"{listingId:N}:{from}:{to}");

        if (!existing.Add(eventId))
        {
            return;
        }

        context.ListingStatusEvents.Add(new ListingStatusEvent
        {
            ListingStatusEventId = eventId,
            ResaleListingId = listingId,
            FromStatusCode = from,
            ToStatusCode = to,
            Reason = reason,
            ActorUserId = actorId,
            OccurredAt = occurredAt
        });
    }

    private static void AddPriceRecord(
        TechWiseDbContext context,
        HashSet<Guid> existing,
        Guid listingId,
        string priceTypeCode,
        decimal amount,
        string currencyCode,
        string sourceReference,
        DateTimeOffset recordedAt)
    {
        var priceId = StableId("price", $"{listingId:N}:{priceTypeCode}:{recordedAt:O}");

        if (!existing.Add(priceId))
        {
            return;
        }

        context.PriceRecords.Add(new PriceRecord
        {
            PriceRecordId = priceId,
            ResaleListingId = listingId,
            PriceTypeCode = priceTypeCode,
            Amount = amount,
            CurrencyCode = currencyCode,
            SourceReference = sourceReference,
            RecordedAt = recordedAt
        });
    }

    private static void AddConditionClaim(
        TechWiseDbContext context,
        HashSet<Guid> existing,
        Guid assetId,
        Guid claimedByUserId,
        string gradeCode,
        string statement,
        DateTimeOffset claimedAt)
    {
        var claimId = StableId("condition-claim", assetId.ToString("N"));

        if (!existing.Add(claimId))
        {
            return;
        }

        context.ConditionClaims.Add(new ConditionClaim
        {
            ConditionClaimId = claimId,
            ProductAssetId = assetId,
            ClaimedByUserId = claimedByUserId,
            ClaimedGradeCode = gradeCode,
            Statement = statement,
            ClaimedAt = claimedAt
        });
    }

    private static void AddConditionAssessment(
        TechWiseDbContext context,
        HashSet<Guid> existing,
        Guid assetId,
        Guid assessedByUserId,
        string gradeCode,
        string detail,
        DateTimeOffset assessedAt)
    {
        var assessmentId = StableId("condition-assessment", assetId.ToString("N"));

        if (!existing.Add(assessmentId))
        {
            return;
        }

        context.ConditionAssessments.Add(new ConditionAssessment
        {
            ConditionAssessmentId = assessmentId,
            ProductAssetId = assetId,
            AssessedByUserId = assessedByUserId,
            GradeCode = gradeCode,
            Detail = detail,
            AssessedAt = assessedAt
        });
    }

    private static void AddUsage(
        TechWiseDbContext context,
        HashSet<Guid> existing,
        Guid assetId,
        string metricCode,
        decimal value,
        string unitCode,
        string notes,
        DateTimeOffset recordedAt)
    {
        var usageId = StableId("usage", $"{assetId:N}:{metricCode}");

        if (!existing.Add(usageId))
        {
            return;
        }

        context.UsageRecords.Add(new UsageRecord
        {
            UsageRecordId = usageId,
            ProductAssetId = assetId,
            UsageMetricCode = metricCode,
            Value = value,
            UnitCode = unitCode,
            Notes = notes,
            RecordedAt = recordedAt
        });
    }

    private static void AddIdentifier(
        TechWiseDbContext context,
        HashSet<Guid> existing,
        Guid assetId,
        string typeCode,
        string value,
        DateTimeOffset recordedAt)
    {
        var identifierId = StableId("identifier", $"{assetId:N}:{typeCode}");

        if (!existing.Add(identifierId))
        {
            return;
        }

        context.ProductAssetIdentifiers.Add(new ProductAssetIdentifier
        {
            ProductAssetIdentifierId = identifierId,
            ProductAssetId = assetId,
            IdentifierTypeCode = typeCode,
            IdentifierValue = value,
            RecordedAt = recordedAt
        });
    }

    private static async Task<HashSet<Guid>> LoadIdsAsync(IQueryable<Guid> query, CancellationToken cancellationToken)
    {
        var ids = await query.ToListAsync(cancellationToken).ConfigureAwait(false);
        return ids.ToHashSet();
    }

    private static Guid StableId(string kind, string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"techwise-demo:{kind}:{key}"));
        return new Guid(hash.AsSpan(0, 16));
    }

    private static decimal RoundPrice(decimal amount) =>
        Math.Round(amount / 10m, MidpointRounding.AwayFromZero) * 10m;

    private static string ReadableCondition(string gradeCode) => gradeCode switch
    {
        ConditionGradeCodes.Excellent => "Excellent",
        ConditionGradeCodes.VeryGood => "Very good",
        ConditionGradeCodes.Good => "Good",
        ConditionGradeCodes.Fair => "Fair",
        ConditionGradeCodes.Poor => "Poor",
        _ => "Not assessed"
    };

    public sealed record DemoSeedResult(
        int Users,
        int Reviews,
        int Listings,
        int Assets,
        string Message);

    private sealed record DemoUser(string Email, Guid UserId);
}

import { apiUrl } from '../../config/env';
import { apiRequest } from './client';
import { getAccessToken } from '../auth/session';

/** Shapes mirror the ASP.NET Core JSON contract (camelCase). */

export interface SpecValue {
  attributeCode: string;
  displayName: string;
  value: string | null;
  unit: string | null;
  verificationStatus: string;
  confidenceLevel: string;
  isDemoData: boolean;
}

export interface ReviewSummary {
  count: number;
  averageRating: number | null;
}

export interface CategorySummary {
  categoryCode: string;
  name: string;
  productCount: number;
}

export interface ProductImageSummary {
  productImageId: string;
  imageUrl: string;
  altText: string;
  caption: string | null;
  sourceReference: string | null;
  licenseCode: string | null;
  isIllustrative: boolean;
}

export interface ProductSummary {
  productId: string;
  name: string;
  brand: string;
  modelNumber: string;
  categoryCode: string;
  categoryName: string;
  referencePrice: number | null;
  currencyCode: string;
  keySpecs: SpecValue[];
  reviews: ReviewSummary;
  images?: ProductImageSummary[];
}

export interface RankedProduct {
  product: ProductSummary;
  matchScore: number;
  matchReasons: string[];
}

export interface PagedResult<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

export interface FactEvidenceSummary {
  evidenceSubmissionId: string;
  evidenceItemId: string;
  evidenceTypeCode: string;
  fileName: string;
  storageReference: string | null;
  submittedAt: string;
  reviewStatus: string;
}

export interface FactConflictSummary {
  informationConflictId: string;
  productFactId: string;
  otherFactId: string;
  otherFactName: string;
  otherValue: string | null;
  otherSourceReference: string | null;
  description: string;
  resolutionStatusCode: string | null;
  detectedAt: string;
}

export interface FactProvenance {
  productFactId: string;
  factName: string;
  displayName: string | null;
  value: string | null;
  producerType: string;
  verificationStatus: string;
  confidenceLevel: string;
  sourceReference: string | null;
  sourcePublisher: string | null;
  isUnsourced: boolean;
  isDemoData: boolean;
  evidence: FactEvidenceSummary[];
  conflicts: FactConflictSummary[];
}

export interface ProductDetail {
  productId: string;
  name: string;
  brand: string;
  modelNumber: string;
  categoryCode: string;
  categoryName: string;
  description: string | null;
  referencePrice: number | null;
  currencyCode: string;
  specifications: SpecValue[];
  facts: FactProvenance[];
  conflictingFacts: FactProvenance[];
  conflicts: FactConflictSummary[];
  reviews: ReviewSummary;
  images?: ProductImageSummary[];
}

export interface ProductTruth {
  productId: string;
  name: string;
  dataQualityNotice: string;
  facts: FactProvenance[];
  conflicts: FactConflictSummary[];
}

export interface IngestFactRequest {
  factName: string;
  attributeCode?: string | null;
  textValue?: string | null;
  numericValue?: number | null;
  booleanValue?: boolean | null;
  unitCode?: string | null;
  producerTypeCode: string;
  verificationStatusCode: string;
  confidenceLevelCode: string;
  source: {
    sourceTypeCode: string;
    sourceReference: string;
    publisherName?: string | null;
    url?: string | null;
  };
  evidenceSubmissionId?: string | null;
}

export interface IngestFactResult {
  productFactId: string;
  created: boolean;
}

export interface RecordConflictRequest {
  otherProductFactId: string;
  description: string;
}

export interface RecordedConflictResult {
  informationConflictId: string;
}

export interface InterpretedTerm {
  term: string;
  meaning: string;
}

export interface AttributeConstraint {
  attributeCode: string;
  minValue: number | null;
  maxValue: number | null;
  booleanValue: boolean | null;
  isInferred: boolean;
  textValue?: string | null;
  operator?: string | null;
}

export interface StructuredRequirements {
  categoryCode: string | null;
  brand: string | null;
  queryText?: string | null;
  minPrice: number | null;
  maxPrice: number | null;
  minRamGb: number | null;
  minStorageGb: number | null;
  minGpuTier: number | null;
  minResolutionWidth: number | null;
  minRefreshHz: number | null;
  minBatteryWh: number | null;
  maxWeightKg: number | null;
  requiresNoiseCancelling: boolean | null;
  attributeConstraints?: AttributeConstraint[];
}

export interface RequirementInterpretation {
  rawText: string;
  requirements: StructuredRequirements;
  interpretedTerms: InterpretedTerm[];
  matchesNothing: boolean;
  explanation: string;
}

export interface SearchResponse {
  interpretation: RequirementInterpretation;
  results: PagedResult<RankedProduct>;
  executedBy: string;
}

export interface AuthUser {
  userId: string;
  email: string;
  displayName: string;
  roles: string[];
}

export interface AuthToken {
  accessToken: string;
  tokenType: string;
  expiresAtUtc: string;
  user: AuthUser;
}

export interface OwnershipPeriodView {
  holder: string;
  isRequester: boolean;
  periodStartAt: string;
  periodEndAt: string | null;
  statusCode: string;
}

export interface AssetSummary {
  productAssetId: string;
  productId: string;
  productName: string;
  brand: string;
  modelNumber: string;
  conditionGrade: string;
  statusCode: string;
  firstAcquiredAt: string;
  ownedSince: string;
  activeListingStatus: string | null;
}

export interface AssetDetail extends AssetSummary {
  description: string | null;
  referencePrice: number | null;
  currencyCode: string;
  ownershipPeriodCount: number;
  hasOpenBlockingCondition: boolean;
  ownershipHistory: OwnershipPeriodView[];
  activeListingId: string | null;
  identifierType: string | null;
  identifierValue: string | null;
  originChannel: string | null;
  originPurchasedAt: string | null;
  conditionClaimGrade: string | null;
  conditionClaimStatement: string | null;
  conditionClaimedAt: string | null;
  conditionAssessedAt: string | null;
  conditionAssessmentDetail: string | null;
  priceHistory?: AssetPriceView[];
}

export interface AssetPriceView {
  priceTypeCode: string;
  amount: number;
  currencyCode: string;
  sourceReference: string | null;
  recordedAt: string;
}

export interface LifecycleEvent {
  eventType: string;
  title: string;
  detail: string | null;
  occurredAt: string;
  isMasked: boolean;
}

export interface UsageEntry {
  usageRecordId: string;
  metricCode: string;
  value: number | null;
  unitCode: string | null;
  notes: string | null;
  recordedAt: string;
}

export interface CriterionContribution {
  criterionCode: string;
  displayName: string;
  rawValue: number | null;
  normalisedScore: number | null;
  weight: number;
  contribution: number;
  note: string;
}

export interface CandidateScore {
  productId: string;
  productName: string;
  brand: string;
  price: number | null;
  rank: number;
  score: number;
  breakdown: CriterionContribution[];
}

export interface DecisionOutcome {
  decisionResultId: string;
  ruleCode: string;
  ruleVersionLabel: string;
  formula: string;
  recommendedProductId: string | null;
  recommendedProductName: string | null;
  recommendedScore: number | null;
  candidates: CandidateScore[];
  notes: string[];
}

export interface LifecycleOption {
  code: string;
  title: string;
  score: number;
  estimatedCost: number | null;
  reasons: string[];
}

export interface LifecycleAdvice {
  productAssetId: string;
  productName: string;
  recommendedOption: string;
  options: LifecycleOption[];
  assumptions: string[];
  explanation: string;
}

export interface EvidenceSummary {
  evidenceSubmissionId: string;
  purposeCode: string;
  reviewStatusCode: string;
  submittedAt: string;
  itemTypes: string[];
  assessmentOutcome: string | null;
  assessmentDetail: string | null;
  isAssessed: boolean;
  itemIds?: string[] | null;
}

export interface ListingSummary {
  resaleListingId: string;
  productAssetId: string;
  productName: string;
  brand: string;
  title: string | null;
  askingPrice: number;
  currencyCode: string;
  statusCode: string;
  sellerConditionGrade: string;
  createdAt: string;
  publishedAt: string | null;
  images?: ProductImageSummary[];
  categoryCode?: string;
  platformConditionGrade?: string | null;
  eligibilityOutcome?: string | null;
  hasAcceptedEvidence?: boolean;
}

export interface PriceHistoryView {
  priceTypeCode: string;
  amount: number;
  currencyCode: string;
  sourceReference: string | null;
  recordedAt: string;
}

export interface AssetLifecycleView {
  identifierType: string | null;
  identifierMasked: string | null;
  firstAcquiredAt: string;
  originChannel: string | null;
  originPurchasedAt: string | null;
  ownershipPeriodCount: number;
  assetStatusCode: string | null;
}

export interface ListingDetail extends ListingSummary {
  productId: string;
  description: string | null;
  sellerDisplayName: string;
  eligibilityAssessedAt: string | null;
  evidence: EvidenceSummary[];
  statusHistory: { from: string; to: string; reason: string | null; occurredAt: string }[];
  isOwnedByRequester: boolean;
  isPurchasable: boolean;
  productModelNumber?: string;
  sellerConditionStatement?: string | null;
  sellerConditionClaimedAt?: string | null;
  platformConditionAssessedAt?: string | null;
  platformConditionDetail?: string | null;
  eligibilityDetail?: string | null;
  eligibilityOwnershipBasisCount?: number;
  eligibilityEvidenceBasisCount?: number;
  eligibilityConditionGrade?: string | null;
  priceHistory?: PriceHistoryView[];
  assetLifecycle?: AssetLifecycleView | null;
  hasOpenBlockingCondition?: boolean;
  blockingConditions?: BlockingConditionView[];
}

export interface ConditionAssessmentView {
  productAssetId: string;
  gradeCode: string;
  detail: string | null;
  assessedAt: string;
  assessedBy: string;
}

export interface BlockingConditionView {
  blockingConditionId: string;
  productAssetId: string;
  resaleListingId: string | null;
  conditionTypeCode: string;
  description: string;
  isBlocking: boolean;
  raisedAt: string;
  resolvedAt: string | null;
}

export interface ComparisonValue {
  displayValue: string | null;
  verificationStatus: string;
  isMissing: boolean;
}

export interface ComparisonAttribute {
  group: string;
  attributeCode: string;
  displayName: string;
  unit: string | null;
  values: ComparisonValue[];
  hasDifference: boolean;
}

export interface ComparisonProduct {
  productId: string;
  name: string;
  brand: string;
  modelNumber: string;
  categoryCode: string;
  categoryName: string;
  referencePrice: number | null;
  currencyCode: string | null;
  reviewCount: number;
  averageRating: number | null;
  verifiedFactCount: number;
  unsourcedFactCount: number;
  containsDemoData: boolean;
  images?: ProductImageSummary[];
}

export interface ComparisonResult {
  products: ComparisonProduct[];
  attributes: ComparisonAttribute[];
  notices: string[];
}

export interface CompatibilityVerdict {
  subjectProductId: string;
  subjectProductName: string;
  targetProductId: string;
  targetProductName: string;
  relationshipType: string;
  outcome: string;
  isUnknown: boolean;
  conditions: string[];
  explanation: string;
  sourceReference: string | null;
  recordedAt: string | null;
}

export interface ReviewQueueItem {
  listing: ListingSummary;
  evidenceCount: number;
  assessedCount: number;
  latestEligibilityOutcome: string | null;
  lastUpdatedAt: string;
}

export interface AssessmentOutcome {
  resaleListingId: string;
  outcome: string;
  satisfiedRequirements: string[];
  unmetRequirements: string[];
  detail: string;
  assessedAt: string;
}

export interface TransferResult {
  resaleListingId: string;
  productAssetId: string;
  previousOwnershipPeriodId: string;
  newOwnershipPeriodId: string;
  ownershipTransferId: string;
  listingStatus: string;
  transferredAt: string;
  notice: string;
}

export interface ReviewView {
  reviewId: string;
  authorDisplayName: string;
  rating: number;
  title: string | null;
  body: string;
  isVerifiedOwnership: boolean;
  createdAt: string;
}

export interface CommerceCartItem {
  productId: string;
  productName: string;
  unitPrice: number;
  currencyCode: string;
  quantity: number;
  brandName?: string;
  categoryName?: string;
  imageUrl?: string | null;
}

export interface CommerceCart {
  cartId: string;
  items: CommerceCartItem[];
  totalAmount: number;
  currencyCode: string;
}

export interface CommerceOrder {
  orderId: string;
  orderReference: string;
  statusCode: string;
  paymentMethodCode: string;
  totalAmount: number;
  currencyCode: string;
  createdAt: string;
  completedAt: string | null;
  deliveryAddress: string | null;
  items: CommerceCartItem[];
}

export interface PaymentAttemptView {
  paymentAttemptId: string;
  providerCode: string;
  statusCode: string;
  amount: number;
  currencyCode: string;
  providerReference: string | null;
  failureReason: string | null;
}

export interface CheckoutResult {
  order: CommerceOrder;
  payment: PaymentAttemptView;
  ownershipCreated: boolean;
  requiresDeliveryConfirmation: boolean;
  replayed: boolean;
}

export type PaymentMethodCode = 'Online' | 'CashOnDelivery';
export type SimulatedPaymentOutcome = 'success' | 'failed' | 'cancelled';

export interface CheckoutRequest {
  idempotencyKey: string;
  paymentMethodCode: PaymentMethodCode;
  deliveryAddress: string;
  simulatedOutcome?: SimulatedPaymentOutcome;
}

function authHeaders(): HeadersInit | undefined {
  const token = getAccessToken();
  return token ? { Authorization: `Bearer ${token}` } : undefined;
}

// ------------------------------------------------------------------ catalogue

export const getCategories = (signal?: AbortSignal) =>
  apiRequest<CategorySummary[]>('/api/v1/catalog/categories', { signal });

export const getProducts = (
  params: Record<string, string | number | string[] | undefined>,
  signal?: AbortSignal,
) => {
  const query = new URLSearchParams();

  Object.entries(params).forEach(([key, value]) => {
    if (Array.isArray(value)) {
      value.filter(Boolean).forEach((item) => query.append(key, item));
    } else if (value !== undefined && value !== '') {
      query.set(key, String(value));
    }
  });

  const suffix = query.toString();
  return apiRequest<PagedResult<RankedProduct>>(
    `/api/v1/catalog/products${suffix ? `?${suffix}` : ''}`,
    { signal },
  );
};

export const getProduct = (productId: string, signal?: AbortSignal) =>
  apiRequest<ProductDetail>(`/api/v1/catalog/products/${productId}`, { signal });

export interface FacetValue {
  value: string;
  count: number;
}

export interface FacetDefinition {
  attributeCode: string;
  displayName: string;
  kind: 'number' | 'text' | 'boolean';
  unit: string | null;
  min: number | null;
  max: number | null;
  values: FacetValue[];
  numericOptions?: number[] | null;
}

export interface CategoryFilterMetadata {
  categoryCode: string;
  categoryName: string;
  brands: string[];
  minPrice: number | null;
  maxPrice: number | null;
  priceOptions: number[];
  facets: FacetDefinition[];
}

export const getFacets = (categoryCode: string, signal?: AbortSignal) =>
  apiRequest<FacetDefinition[]>(`/api/v1/catalog/facets?category=${encodeURIComponent(categoryCode)}`, { signal });

export const getFilterMetadata = (categoryCode: string, signal?: AbortSignal) =>
  apiRequest<CategoryFilterMetadata>(`/api/v1/catalog/filter-metadata?category=${encodeURIComponent(categoryCode)}`, { signal });

export const getProductTruth = (productId: string, signal?: AbortSignal) =>
  apiRequest<ProductTruth>(`/api/v1/catalog/products/${productId}/truth`, { signal });

/** Backend-validated truth writes. The UI never decides what is verified or owned. */
export const ingestProductFact = (productId: string, request: IngestFactRequest) =>
  apiRequest<IngestFactResult>(`/api/v1/product-truth/products/${productId}/facts`, {
    method: 'POST',
    json: request,
    headers: authHeaders(),
  });

export const recordProductConflict = (
  productId: string,
  productFactId: string,
  request: RecordConflictRequest,
) =>
  apiRequest<RecordedConflictResult>(
    `/api/v1/product-truth/products/${productId}/facts/${productFactId}/conflicts`,
    { method: 'POST', json: request, headers: authHeaders() },
  );

export const getProductReviews = (productId: string, signal?: AbortSignal) =>
  apiRequest<ReviewView[]>(`/api/v1/catalog/products/${productId}/reviews`, { signal });

// --------------------------------------------------------------------- search

export const search = (text: string, page = 1, pageSize = 20, signal?: AbortSignal) =>
  apiRequest<SearchResponse>('/api/v1/search', {
    method: 'POST',
    json: { text, page, pageSize },
    signal,
    // The provider may be a reasoning model behind a 30 s backend timeout; the browser must not
    // abandon the request earlier than the backend can finish its deterministic fallback path.
    timeoutMs: 40_000,
  });

// ----------------------------------------------------------------------- auth

export const register = (email: string, displayName: string, password: string) =>
  apiRequest<AuthToken>('/api/v1/auth/register', {
    method: 'POST',
    json: { email, displayName, password },
  });

export const signIn = (email: string, password: string) =>
  apiRequest<AuthToken>('/api/v1/auth/sign-in', { method: 'POST', json: { email, password } });

export const getMe = (signal?: AbortSignal) =>
  apiRequest<AuthUser>('/api/v1/auth/me', { signal, headers: authHeaders() });

// ------------------------------------------------------------------ commerce

export const getCart = (signal?: AbortSignal) =>
  apiRequest<CommerceCart>('/api/v1/commerce/cart', { signal, headers: authHeaders() });

export const addCartItem = (productId: string, quantity = 1) =>
  apiRequest<CommerceCart>('/api/v1/commerce/cart/items', {
    method: 'POST',
    json: { productId, quantity },
    headers: authHeaders(),
  });

export const removeCartItem = (productId: string) =>
  apiRequest<CommerceCart>(`/api/v1/commerce/cart/items/${productId}`, {
    method: 'DELETE',
    headers: authHeaders(),
  });

/** Sets the absolute quantity of an existing line; the backend enforces 1–20. */
export const updateCartItem = (productId: string, quantity: number) =>
  apiRequest<CommerceCart>(`/api/v1/commerce/cart/items/${productId}`, {
    method: 'PUT',
    json: { quantity },
    headers: authHeaders(),
  });

export const getOrders = (signal?: AbortSignal) =>
  apiRequest<CommerceOrder[]>('/api/v1/commerce/orders', { signal, headers: authHeaders() });

/**
 * Server-authoritative checkout. The browser supplies an idempotency key, a payment method and a
 * delivery address; it never supplies a payment or ownership result. The simulated outcome is used
 * only by the mock provider in development/testing and is ignored in production.
 */
export const checkout = (request: CheckoutRequest) =>
  apiRequest<CheckoutResult>('/api/v1/commerce/checkout', {
    method: 'POST',
    json: request,
    headers: authHeaders(),
  });

export const checkoutListing = (listingId: string, request: CheckoutRequest) =>
  apiRequest<CheckoutResult>(`/api/v1/commerce/listings/${listingId}/checkout`, {
    method: 'POST',
    json: request,
    headers: authHeaders(),
  });

export const confirmDelivery = (orderId: string) =>
  apiRequest<CheckoutResult>(`/api/v1/commerce/orders/${orderId}/confirm-delivery`, {
    method: 'POST',
    headers: authHeaders(),
  });

// ------------------------------------------------------------------ ownership

export const getMyAssets = (signal?: AbortSignal) =>
  apiRequest<AssetSummary[]>('/api/v1/ownership/assets', { signal, headers: authHeaders() });

export const getAsset = (assetId: string, signal?: AbortSignal) =>
  apiRequest<AssetDetail>(`/api/v1/ownership/assets/${assetId}`, { signal, headers: authHeaders() });

export const getTimeline = (assetId: string, signal?: AbortSignal) =>
  apiRequest<LifecycleEvent[]>(`/api/v1/ownership/assets/${assetId}/timeline`, {
    signal,
    headers: authHeaders(),
  });

export const getUsage = (assetId: string, signal?: AbortSignal) =>
  apiRequest<UsageEntry[]>(`/api/v1/ownership/assets/${assetId}/usage`, {
    signal,
    headers: authHeaders(),
  });

export const registerAsset = (productId: string) =>
  apiRequest<AssetSummary>('/api/v1/ownership/assets', {
    method: 'POST',
    json: { productId },
    headers: authHeaders(),
  });

// ------------------------------------------------------------------- decision

export const evaluateDecision = (candidateProductIds: string[], budgetMaximum?: number) =>
  apiRequest<DecisionOutcome>('/api/v1/decision/evaluate', {
    method: 'POST',
    json: { candidateProductIds, budgetMaximum },
    headers: authHeaders(),
  });

export interface InterviewOption {
  value: string;
  label: string;
  description: string | null;
}

export interface InterviewQuestion {
  id: string;
  prompt: string;
  /** Backend-declared semantics: single | multiple | number | range | boolean | text. */
  kind: string;
  options: InterviewOption[];
  hint: string | null;
  min?: number | null;
  max?: number | null;
  step?: number | null;
  maxSelections?: number | null;
}

/** Scalar for one answer; array for a multi-select answer. The backend converter accepts both. */
export type InterviewAnswer = string | string[];

export interface InterviewPlan {
  categoryCode: string;
  questions: InterviewQuestion[];
  generatedBy: string;
  contextSummary: string;
}

export interface RecommendationExplanation {
  summary: string;
  why: string[];
  tradeOffs: string[];
  alternative: string | null;
  generatedBy: string;
  fallbackReason: string | null;
}

export interface RecommendationResult {
  outcome: DecisionOutcome;
  weights: Record<string, number>;
  explanation: RecommendationExplanation;
}

export const getDecisionInterview = (candidateProductIds: string[], categoryCode?: string) =>
  apiRequest<InterviewPlan>('/api/v1/decision/interview', {
    method: 'POST',
    json: { candidateProductIds, categoryCode },
    headers: authHeaders(),
    timeoutMs: 40_000,
  });

export const getRecommendation = (
  candidateProductIds: string[],
  answers: Record<string, InterviewAnswer>,
  categoryCode?: string,
) =>
  apiRequest<RecommendationResult>('/api/v1/decision/recommend', {
    method: 'POST',
    json: { candidateProductIds, answers, categoryCode },
    headers: authHeaders(),
    timeoutMs: 40_000,
  });

export const getLifecycleAdvice = (productAssetId: string, budget?: number) =>
  apiRequest<LifecycleAdvice>('/api/v1/lifecycle/advise', {
    method: 'POST',
    json: { productAssetId, budget },
    headers: authHeaders(),
  });

// ------------------------------------------------------------------ marketplace

export const getMarketListings = (signal?: AbortSignal) =>
  apiRequest<ListingSummary[]>('/api/v1/marketplace/listings', { signal });

export const getListing = (listingId: string, signal?: AbortSignal) =>
  apiRequest<ListingDetail>(`/api/v1/marketplace/listings/${listingId}`, {
    signal,
    headers: authHeaders(),
  });

export const getMyListings = (signal?: AbortSignal) =>
  apiRequest<ListingSummary[]>('/api/v1/marketplace/my-listings', { signal, headers: authHeaders() });

export interface CreateListingInput {
  productAssetId: string;
  title: string;
  askingPrice: number;
  description?: string;
  sellerConditionGradeCode?: string;
  conditionStatement?: string;
  identifierTypeCode?: string;
  identifierValue?: string;
}

export const createListing = (input: CreateListingInput) =>
  apiRequest<ListingSummary>('/api/v1/marketplace/listings', {
    method: 'POST',
    json: input,
    headers: authHeaders(),
  });

export const updateListingPrice = (listingId: string, askingPrice: number) =>
  apiRequest<ListingSummary>(`/api/v1/marketplace/listings/${listingId}/price`, {
    method: 'PATCH',
    json: { askingPrice },
    headers: authHeaders(),
  });

/** Reviewer-only platform assessment. This never overwrites the seller's claim. */
export const assessListingCondition = (listingId: string, gradeCode: string, detail?: string) =>
  apiRequest<ConditionAssessmentView>(`/api/v1/marketplace/listings/${listingId}/condition`, {
    method: 'POST',
    json: { gradeCode, detail },
    headers: authHeaders(),
  });

export const raiseBlockingCondition = (
  listingId: string,
  conditionTypeCode: string,
  description: string,
) =>
  apiRequest<BlockingConditionView>(`/api/v1/marketplace/listings/${listingId}/blocking-conditions`, {
    method: 'POST',
    json: { conditionTypeCode, description },
    headers: authHeaders(),
  });

export const resolveBlockingCondition = (blockingConditionId: string) =>
  apiRequest<BlockingConditionView>(`/api/v1/marketplace/blocking-conditions/${blockingConditionId}/resolve`, {
    method: 'POST',
    headers: authHeaders(),
  });

export const submitListing = (listingId: string) =>
  apiRequest<ListingSummary>(`/api/v1/marketplace/listings/${listingId}/submit`, {
    method: 'POST',
    headers: authHeaders(),
  });

export const publishListing = (listingId: string) =>
  apiRequest<ListingSummary>(`/api/v1/marketplace/listings/${listingId}/publish`, {
    method: 'POST',
    headers: authHeaders(),
  });

export const transferListing = (listingId: string, purchaseOrderId: string) =>
  apiRequest<TransferResult>(`/api/v1/marketplace/listings/${listingId}/transfer`, {
    method: 'POST',
    json: { purchaseOrderId },
    headers: authHeaders(),
  });

export const submitReview = (input: {
  productAssetId: string;
  rating: number;
  title?: string;
  body: string;
}) =>
  apiRequest<ReviewView>('/api/v1/reviews', {
    method: 'POST',
    json: {
      productAssetId: input.productAssetId,
      rating: input.rating,
      title: input.title?.trim() || null,
      body: input.body,
    },
    headers: authHeaders(),
  });

// -------------------------------------------------------------------- compare

export const compareProducts = (productIds: string[], signal?: AbortSignal) =>
  apiRequest<ComparisonResult>(`/api/v1/compare?ids=${productIds.join(',')}`, { signal });

// -------------------------------------------------------------- compatibility

export const evaluateCompatibility = (
  subjectProductId: string,
  targetProductId: string,
  relationshipType?: string,
  signal?: AbortSignal,
) => {
  const query = new URLSearchParams({ subjectProductId, targetProductId });

  if (relationshipType) {
    query.set('relationshipType', relationshipType);
  }

  return apiRequest<CompatibilityVerdict>(`/api/v1/compatibility?${query}`, { signal });
};

export const getCompatibilityAssertions = (productId: string, signal?: AbortSignal) =>
  apiRequest<CompatibilityVerdict[]>(`/api/v1/compatibility/product/${productId}`, { signal });

// ------------------------------------------------------------------- reviewer

export const getReviewQueue = (signal?: AbortSignal) =>
  apiRequest<ReviewQueueItem[]>('/api/v1/marketplace/review-queue', { signal, headers: authHeaders() });

export const assessEvidence = (
  listingId: string,
  evidenceSubmissionId: string,
  outcomeCode: string,
  detail?: string,
) =>
  apiRequest<EvidenceSummary>(
    `/api/v1/marketplace/listings/${listingId}/evidence/${evidenceSubmissionId}/assessment`,
    {
      method: 'POST',
      json: { outcomeCode, detail },
      headers: authHeaders(),
    },
  );

export const runEligibility = (listingId: string) =>
  apiRequest<AssessmentOutcome>(`/api/v1/marketplace/listings/${listingId}/eligibility`, {
    method: 'POST',
    headers: authHeaders(),
  });

export async function downloadEvidenceFile(listingId: string, evidenceId: string): Promise<Blob> {
  const response = await fetch(
    `${apiUrl(`/api/v1/marketplace/listings/${listingId}/evidence/${evidenceId}/file`)}`,
    { headers: authHeaders() ?? {} },
  );

  if (!response.ok) {
    throw new Error(`The evidence file could not be opened (status ${response.status}).`);
  }

  return response.blob();
}

export async function uploadEvidenceFile(
  listingId: string,
  file: File,
  evidenceTypeCode = 'Receipt',
): Promise<EvidenceSummary> {
  const form = new FormData();
  form.set('file', file);
  form.set('evidenceTypeCode', evidenceTypeCode);

  return apiRequest<EvidenceSummary>(`/api/v1/marketplace/listings/${listingId}/evidence/file`, {
    method: 'POST',
    body: form,
    headers: authHeaders(),
    timeoutMs: 30_000,
  });
}

export function formatMoney(amount: number | null, currency = 'EGP'): string {
  if (amount === null || Number.isNaN(amount)) {
    return '—';
  }

  const code = (currency || 'EGP').toUpperCase();

  try {
    return new Intl.NumberFormat('en-GB', {
      style: 'currency',
      currency: code,
      maximumFractionDigits: 2,
      minimumFractionDigits: 0,
    }).format(amount);
  } catch {
    // An unknown code is still shown honestly next to the number.
    return `${amount.toLocaleString('en-US', { maximumFractionDigits: 2 })} ${code}`.trim();
  }
}

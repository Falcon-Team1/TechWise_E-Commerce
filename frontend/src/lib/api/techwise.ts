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

export interface CategoryCapabilities {
  supportsCompatibility: boolean;
  supportsConditionGrading: boolean;
  supportsSerialEvidence: boolean;
  supportsExpiryOrShelfLife: boolean;
  supportsEditionOrFormat: boolean;
}

export interface CategorySummary {
  categoryCode: string;
  name: string;
  productCount: number;
  capabilities?: CategoryCapabilities | null;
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

export interface DiscoveryReason {
  label: string;
  detail: string;
  attributeCode?: string | null;
}

export interface DiscoveryCard {
  productId: string;
  name: string;
  brand: string;
  categoryCode: string;
  price: number | null;
  currencyCode: string;
  group: 'balanced' | 'specialist' | string;
  bestFor: string;
  tradeOff?: string | null;
  score: number;
  reasons: DiscoveryReason[];
  images: ProductImageSummary[];
}

export interface DiscoveryGroup {
  key: string;
  title: string;
  explanation: string;
  items: DiscoveryCard[];
}

export interface DiscoveryResult {
  groups: DiscoveryGroup[];
  requestedNeeds: string[];
  note?: string | null;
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
  capabilities?: CategoryCapabilities | null;
}

export interface SupplierSummary {
  supplierId: string;
  supplierCode: string;
  displayName: string;
  isInternal: boolean;
  homepageUrl: string | null;
}

export interface ProductOfferView {
  productOfferId: string;
  productId: string;
  productName: string;
  variantKey: string;
  conditionCode: string;
  nativePrice: number;
  currencyCode: string;
  shippingAmount: number | null;
  availabilityCode: string;
  isPurchasableInternally: boolean;
  sourceUrl: string;
  observedAt: string;
  supplier: SupplierSummary;
}

export interface ProductOfferComparison {
  productId: string;
  productName: string;
  referenceOffer: ProductOfferView | null;
  qualifyingOffers: ProductOfferView[];
  shippingBasis: string;
  emptyReason: string;
  rule: string;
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
  /** Present only for a deterministic fallback: why the sentence was not AI-interpreted. */
  fallbackReason?: string | null;
  /** Balanced-first and specialist-second recommendation view; null for exact product lookup. */
  discovery?: DiscoveryResult | null;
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
  refreshToken?: string;
  refreshTokenExpiresAtUtc?: string;
  user: AuthUser;
}

export interface PasswordResetAccepted {
  status: string;
  message: string;
}

export interface PasswordResetTokenStatus {
  isValid: boolean;
  expiresAtUtc: string | null;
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
  originalSizeBytes?: number | null;
  storedSizeBytes?: number | null;
}

export interface ListingPhotoSummary {
  listingPhotoId: string;
  resaleListingId: string;
  fileName: string;
  contentType: string;
  originalSizeBytes: number;
  sizeBytes: number;
  pixelWidth: number;
  pixelHeight: number;
  displayOrder: number;
  createdAt: string;
  url: string;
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
  sealConditionCode?: string | null;
  resaleAllowed?: boolean;
  requiresSealedItem?: boolean;
  categoryEvidenceChecklist?: CategoryEvidenceChecklistItem[];
  photos?: ListingPhotoSummary[];
}

export interface CategoryEvidenceChecklistItem {
  evidenceTypeCode: string;
  label: string;
  isMandatory: boolean;
  isSatisfied: boolean;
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
  isNotApplicable: boolean;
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
  productOfferId?: string | null;
  supplierName?: string | null;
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
  dataType?: 'number' | 'enum' | 'boolean' | 'text';
  unit: string | null;
  min: number | null;
  max: number | null;
  values: FacetValue[];
  numericOptions?: number[] | null;
  facetType?: 'Range' | 'MultiSelect' | 'Toggle' | 'None';
  isFilterable?: boolean;
  displayOrder?: number;
}

export interface CategoryFilterMetadata {
  categoryCode: string;
  categoryName: string;
  brands: string[];
  minPrice: number | null;
  maxPrice: number | null;
  priceOptions: number[];
  facets: FacetDefinition[];
  /** Native currency of the category's offers; null when the result mixes currencies. */
  currencyCode?: string | null;
}

export interface CatalogueFilterParams {
  brand?: string[];
  maxPrice?: string;
  attrs?: string[];
  currency?: string;
}

function appendCatalogueFilters(query: URLSearchParams, filters: CatalogueFilterParams): void {
  filters.brand?.filter(Boolean).forEach((brand) => query.append('brand', brand));

  if (filters.maxPrice) {
    query.set('maxPrice', filters.maxPrice);
  }

  if (filters.currency) {
    query.set('currency', filters.currency);
  }

  filters.attrs?.filter(Boolean).forEach((attr) => query.append('attr', attr));
}

export const getFacets = (
  categoryCode: string,
  filters: CatalogueFilterParams = {},
  signal?: AbortSignal,
) => {
  const query = new URLSearchParams();

  if (categoryCode) {
    query.set('category', categoryCode);
  }

  appendCatalogueFilters(query, filters);
  const suffix = query.toString();

  return apiRequest<FacetDefinition[]>(
    `/api/v1/catalog/facets${suffix ? `?${suffix}` : ''}`,
    { signal },
  );
};

export const getFilterMetadata = (
  categoryCode: string,
  filters: CatalogueFilterParams = {},
  signal?: AbortSignal,
) => {
  const query = new URLSearchParams();

  if (categoryCode) {
    query.set('category', categoryCode);
  }

  appendCatalogueFilters(query, filters);
  const suffix = query.toString();

  return apiRequest<CategoryFilterMetadata>(
    `/api/v1/catalog/filter-metadata${suffix ? `?${suffix}` : ''}`,
    { signal },
  );
};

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

// ---------------------------------------------------------- supplier offers

export const getProductOffers = (productId: string, signal?: AbortSignal) =>
  apiRequest<ProductOfferView[]>(`/api/v1/catalog/products/${productId}/offers`, { signal });

/**
 * Best-deal comparison for one product. Omitting the reference id selects the cheapest available
 * offer on the backend and returns it, so the UI never invents a reference.
 */
export const getProductOfferComparison = (
  productId: string,
  referenceOfferId?: string,
  signal?: AbortSignal,
) => {
  const query = referenceOfferId ? `?referenceOfferId=${encodeURIComponent(referenceOfferId)}` : '';

  return apiRequest<ProductOfferComparison>(
    `/api/v1/catalog/products/${productId}/offers/best-deal${query}`,
    { signal },
  );
};

// ------------------------------------------------------- single-product fit

export interface ProductFitOption {
  value: string;
  label: string;
}

/**
 * A short question tied to the open product's category and recorded facts. Question ids and option
 * values are backend-owned; the UI only renders and submits them.
 */
export interface ProductFitQuestion {
  id: string;
  prompt: string;
  kind: string;
  options: ProductFitOption[];
  hint: string | null;
  min?: number | null;
  max?: number | null;
  step?: number | null;
  unit?: string | null;
  currency?: string | null;
  weight: number;
  isMustHave: boolean;
}

export interface ProductFitPlan {
  productId: string;
  productName: string;
  categoryCode: string;
  price: number | null;
  currency: string;
  questions: ProductFitQuestion[];
  generatedBy: string;
  contextSummary: string;
}

export interface ProductFitAnswer {
  questionId: string;
  value: string;
}

export interface ProductFitCheck {
  questionId: string;
  question: string;
  answerLabel: string;
  /** `fit`, `does_not_fit`, `unknown`, or `not_applicable`. */
  status: string;
  explanation: string;
  recordedValue: string | null;
  sourceStatus: string | null;
}

export interface ProductFitResult {
  productId: string;
  productName: string;
  showMatchPercent: boolean;
  matchPercent: number;
  matchLabel: string;
  answered: number;
  evaluable: number;
  evidenceCoveragePercent: number;
  checks: ProductFitCheck[];
  fits: string[];
  doesNotFit: string[];
  unknown: string[];
  summary: string;
  generatedBy: string;
  fallbackReason: string | null;
}

export const getProductFitQuestions = (productId: string, signal?: AbortSignal) =>
  apiRequest<ProductFitPlan>(`/api/v1/product-fit/${productId}/questions`, { signal });

export const evaluateProductFit = (productId: string, answers: ProductFitAnswer[]) =>
  apiRequest<ProductFitResult>(`/api/v1/product-fit/${productId}/evaluate`, {
    method: 'POST',
    json: { answers },
  });

export interface ProductFitExplanation {
  productId: string;
  summary: string;
  generatedBy: string;
  fallbackReason: string | null;
}

/**
 * Upgrade the deterministic summary with a grounded provider narrative. This is a separate request
 * so a slow provider never delays the fit verdict itself.
 */
export const explainProductFit = (productId: string, answers: ProductFitAnswer[]) =>
  apiRequest<ProductFitExplanation>(`/api/v1/product-fit/${productId}/explain`, {
    method: 'POST',
    json: { answers },
    timeoutMs: 60_000,
  });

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

/**
 * Re-runs a search with the shopper's edited interpretation. Only structured requirements are sent;
 * the backend validates and executes them through the same typed query as the original search.
 */
export const refineSearch = (
  requirements: StructuredRequirements,
  aiInterpreted = false,
  signal?: AbortSignal,
) =>
  apiRequest<SearchResponse>('/api/v1/search/refine', {
    method: 'POST',
    json: { requirements, aiInterpreted },
    signal,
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

// ------------------------------------------------------------- account recovery

export const refreshAuthSession = (refreshToken: string) =>
  apiRequest<AuthToken>('/api/v1/auth/refresh', { method: 'POST', json: { refreshToken } });

export const signOutSession = (refreshToken: string | null) =>
  apiRequest<void>('/api/v1/auth/logout', {
    method: 'POST',
    json: refreshToken ? { refreshToken } : {},
    headers: authHeaders(),
  });

export const requestPasswordReset = (email: string) =>
  apiRequest<PasswordResetAccepted>('/api/v1/auth/password-reset/request', {
    method: 'POST',
    json: { email },
  });

export const validatePasswordReset = (token: string) =>
  apiRequest<PasswordResetTokenStatus>('/api/v1/auth/password-reset/validate', {
    method: 'POST',
    json: { token },
  });

export const completePasswordReset = (token: string, newPassword: string) =>
  apiRequest<void>('/api/v1/auth/password-reset/complete', {
    method: 'POST',
    json: { token, newPassword },
  });

// -------------------------------------------------------------------- admin

export interface AdminUserView {
  userId: string;
  email: string;
  displayName: string;
  accountStatusCode: string;
  roles: string[];
}

export interface AdminRoleChangeAuditEntry {
  action: string;
  actorUserId: string | null;
  targetId: string;
  outcome: string;
  eventAt: string;
  metadataJson: string | null;
}

export const getAdminUsers = (
  params: { email?: string; take?: number } = {},
  signal?: AbortSignal,
) => {
  const search = new URLSearchParams();

  if (params.email) {
    search.set('email', params.email);
  }

  if (params.take) {
    search.set('take', String(params.take));
  }

  const query = search.toString();

  return apiRequest<AdminUserView[]>(`/api/v1/admin/users${query ? `?${query}` : ''}`, {
    signal,
    headers: authHeaders(),
  });
};

export const grantUserRole = (userId: string, roleCode: string) =>
  apiRequest<AdminUserView>(`/api/v1/admin/users/${userId}/roles`, {
    method: 'POST',
    json: { roleCode },
    headers: authHeaders(),
  });

export const revokeUserRole = (userId: string, roleCode: string) =>
  apiRequest<AdminUserView>(
    `/api/v1/admin/users/${userId}/roles/${encodeURIComponent(roleCode)}`,
    { method: 'DELETE', headers: authHeaders() },
  );

export const getRoleChangeAudit = (signal?: AbortSignal) =>
  apiRequest<AdminRoleChangeAuditEntry[]>('/api/v1/admin/audit/role-changes', {
    signal,
    headers: authHeaders(),
  });

// ------------------------------------------------------------------ commerce

export const getCart = (signal?: AbortSignal) =>
  apiRequest<CommerceCart>('/api/v1/commerce/cart', { signal, headers: authHeaders() });

export const addCartItem = (productId: string, quantity = 1, offerId?: string) =>
  apiRequest<CommerceCart>('/api/v1/commerce/cart/items', {
    method: 'POST',
    json: offerId ? { productId, quantity, offerId } : { productId, quantity },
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
    // Provider attempt plus deterministic fallback can exceed 40 s.
    timeoutMs: 60_000,
  });

export const getRecommendation = (
  candidateProductIds: string[],
  answers: Record<string, InterviewAnswer>,
  categoryCode?: string,
  questions?: InterviewQuestion[],
) =>
  apiRequest<RecommendationResult>('/api/v1/decision/recommend', {
    method: 'POST',
    json: { candidateProductIds, answers, categoryCode, questions },
    headers: authHeaders(),
    // The provider attempt plus the deterministic fallback can exceed 40 s; the browser must not
    // abandon a request the backend still completes successfully.
    timeoutMs: 60_000,
  });

export const getLifecycleAdvice = (productAssetId: string, budget?: number) =>
  apiRequest<LifecycleAdvice>('/api/v1/lifecycle/advise', {
    method: 'POST',
    json: { productAssetId, budget },
    headers: authHeaders(),
  });

// -------------------------------------------------------------------- account

export interface SavedComparisonProduct {
  productId: string;
  name: string;
  brand: string;
  categoryCode: string;
}

export interface SavedComparisonSummary {
  savedComparisonId: string;
  name: string;
  createdAt: string;
  products: SavedComparisonProduct[];
}

export const saveComparison = (name: string, productIds: string[]) =>
  apiRequest<SavedComparisonSummary>('/api/v1/comparisons/saved', {
    method: 'POST',
    json: { name, productIds },
    headers: authHeaders(),
  });

export const getSavedComparisons = (signal?: AbortSignal) =>
  apiRequest<SavedComparisonSummary[]>('/api/v1/comparisons/saved', {
    signal,
    headers: authHeaders(),
  });

export const getSavedComparison = (savedComparisonId: string, signal?: AbortSignal) =>
  apiRequest<SavedComparisonSummary>(`/api/v1/comparisons/saved/${savedComparisonId}`, {
    signal,
    headers: authHeaders(),
  });

export const renameSavedComparison = (savedComparisonId: string, name: string) =>
  apiRequest<SavedComparisonSummary>(`/api/v1/comparisons/saved/${savedComparisonId}`, {
    method: 'PATCH',
    json: { name },
    headers: authHeaders(),
  });

export const deleteSavedComparison = (savedComparisonId: string) =>
  apiRequest<void>(`/api/v1/comparisons/saved/${savedComparisonId}`, {
    method: 'DELETE',
    headers: authHeaders(),
  });

export interface FilterPreset {
  categoryCode: string;
  query: string;
}

/**
 * The stored preference document. Defaults are created by the backend on first read, so this is
 * always a complete view. <c>theme</c> accepts `light`, `dark`, or `system`.
 */
export interface UserPreferencesView {
  defaultCategoryCode: string | null;
  preferredCurrencyCode: string | null;
  filterPresets: FilterPreset[];
  onboardingCompleted: boolean;
  theme: string;
  emailNotificationsEnabled: boolean;
  locale: string | null;
  updatedAt: string;
}

export interface UpdateUserPreferencesRequest {
  defaultCategoryCode?: string | null;
  preferredCurrencyCode?: string | null;
  filterPresets?: FilterPreset[] | null;
  onboardingCompleted?: boolean;
  theme?: string;
  emailNotificationsEnabled?: boolean;
  locale?: string | null;
}

export const getUserPreferences = (signal?: AbortSignal) =>
  apiRequest<UserPreferencesView>('/api/v1/me/preferences', {
    signal,
    headers: authHeaders(),
  });

export const updateUserPreferences = (request: UpdateUserPreferencesRequest) =>
  apiRequest<UserPreferencesView>('/api/v1/me/preferences', {
    method: 'PATCH',
    json: request,
    headers: authHeaders(),
  });

export interface DecisionHistorySummary {
  decisionRequestId: string;
  createdAt: string;
  intentText: string | null;
  budgetMaximum: number | null;
  currencyCode: string;
  candidateCount: number;
  recommendedProductName: string | null;
  topScore: number | null;
}

export interface DecisionHistoryCandidate {
  productId: string;
  name: string;
  brand: string;
  categoryCode: string;
  productAssetIds: string[];
}

export interface DecisionHistoryRank {
  productId: string;
  name: string;
  rank: number;
  score: number;
  breakdown: CriterionContribution[];
}

export interface DecisionHistoryDetail {
  decisionRequestId: string;
  createdAt: string;
  intentText: string | null;
  budgetMaximum: number | null;
  currencyCode: string;
  ruleCode: string;
  ruleVersionLabel: string;
  summary: string | null;
  candidates: DecisionHistoryCandidate[];
  ranking: DecisionHistoryRank[];
}

export const getDecisionHistory = (signal?: AbortSignal) =>
  apiRequest<DecisionHistorySummary[]>('/api/v1/decisions/history', {
    signal,
    headers: authHeaders(),
  });

export const getDecisionHistoryDetail = (decisionRequestId: string, signal?: AbortSignal) =>
  apiRequest<DecisionHistoryDetail>(`/api/v1/decisions/history/${decisionRequestId}`, {
    signal,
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
  sealConditionCode?: string;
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

/** Seller-selected public photo. The server re-encodes it and stores the bytes in the database. */
export async function uploadListingPhoto(listingId: string, file: File): Promise<ListingPhotoSummary> {
  const form = new FormData();
  form.set('file', file);

  return apiRequest<ListingPhotoSummary>(`/api/v1/marketplace/listings/${listingId}/photos`, {
    method: 'POST',
    body: form,
    headers: authHeaders(),
    timeoutMs: 30_000,
  });
}

export const getListingPhotos = (listingId: string, signal?: AbortSignal) =>
  apiRequest<ListingPhotoSummary[]>(`/api/v1/marketplace/listings/${listingId}/photos`, {
    signal,
    headers: authHeaders(),
  });

/** Reads the bytes through the access-checked endpoint; no storage path is exposed. */
export async function fetchListingPhoto(listingId: string, photoId: string): Promise<Blob> {
  const response = await fetch(
    apiUrl(`/api/v1/marketplace/listings/${listingId}/photos/${photoId}/file`),
    { headers: authHeaders() ?? {} },
  );

  if (!response.ok) {
    throw new Error(`The listing photo could not be opened (status ${response.status}).`);
  }

  return response.blob();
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

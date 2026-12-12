/**
 * Route catalogue.
 *
 * The academic 51-route map is retained for source traceability. The working app
 * collapses overlapping deep links onto real surfaces instead of inventing new
 * screens: aliases resolve to the nearest working page, and the `implemented`
 * flag records surfaces that are genuinely live rather than redirects.
 */

export type RouteGroup =
  | 'Entry'
  | 'Auth'
  | 'Discover'
  | 'Product'
  | 'Decide'
  | 'Own'
  | 'Sell'
  | 'Market'
  | 'Docs'
  | 'System';

export interface AppRoute {
  id: string;
  /** Primary path. */
  path: string;
  /** Extra paths that resolve to the same surface. */
  aliases?: string[];
  title: string;
  group: RouteGroup;
  purpose: string;
  /** Overrides the group phase when the route lands in a different phase. */
  phase?: string;
  /** Overrides the group-level planned work. */
  planned?: string[];
  /** Dynamic segment names, shown in the placeholder metadata. */
  params?: string[];
  /** Implemented in the foundation. */
  implemented?: boolean;
  /** Foundation-only route, not part of the 51 product routes. */
  internal?: boolean;
}

export interface GroupPlan {
  phase: string;
  items: string[];
}

export const groupPlans: Record<RouteGroup, GroupPlan> = {
  Entry: {
    phase: 'Phase 1 — Application foundation',
    items: [
      'Shell, navigation, and route registration',
      'Responsive layout and accessibility baseline',
      'Loading, empty, and error state primitives',
    ],
  },
  Auth: {
    phase: 'Phase 4 — Authentication and authorization',
    items: [
      'Real authentication provider (OD-02 pending selection)',
      'Session handling and protected routes',
      'Server-enforced role-based access',
      'Inline validation and submission states',
    ],
  },
  Discover: {
    phase: 'Phases 5–6 — Catalog, search, and smart filtering',
    items: [
      'Catalog and taxonomy data from the backend',
      'Natural-language search with ranked results',
      'Working filters backed by backend query state',
      'Match reasons and evidence-aware ranking',
    ],
  },
  Product: {
    phase: 'Phases 5–7 — Catalog and product truth',
    items: [
      'Product dossier and specification tables',
      'Evidence tiers with visible source citations',
      'Verified reviews gated by ownership',
      'Alternatives ranked against the same criteria',
    ],
  },
  Decide: {
    phase: 'Phases 8–9 — Compatibility and decision engine',
    items: [
      'Backend-computed compatibility verdicts',
      'Weighted criteria re-ranked by the backend',
      'Trade-offs, total cost, and risk register',
      'Final readiness summary before acquisition',
    ],
  },
  Own: {
    phase: 'Phase 10 — Ownership and lifecycle',
    items: [
      'User fleet with computed aggregate value',
      'Asset details restricted to the current owner',
      'Append-only lifecycle timeline',
      'Custody periods with masked counterparties',
      'Blocking conditions for disputes',
    ],
  },
  Sell: {
    phase: 'Phase 11 — Resell eligibility and evidence',
    items: [
      'Ownership validated by the backend',
      'Category-specific evidence gates',
      'Real file upload with type and size validation',
      'Rejection reasons and remediation paths',
    ],
  },
  Market: {
    phase: 'Phase 12 — Second-life marketplace',
    items: [
      'Listings with evidence state and trust summary',
      'Three transaction-facing evidence tiers kept visually distinct',
      'Offer initiation and purchase review',
      'Escrow and custody handshake (OD-07 pending)',
    ],
  },
  Docs: {
    phase: 'Phases 14–16 — Integration, QA, and delivery',
    items: [
      'Living documentation of the implemented surface',
      'Source-to-prototype traceability',
      'UX audit results and open gaps',
      'Verification evidence for each phase',
    ],
  },
  System: {
    phase: 'Phase 1 — Application foundation',
    items: [
      'Unknown-route recovery',
      'Route catalogue and navigation recovery',
      'Consistent problem+json error presentation',
    ],
  },
};

export const productRoutes: AppRoute[] = [
  {
    id: 'splash',
    path: '/splash',
    title: 'Legacy splash link',
    group: 'Entry',
    purpose: 'Legacy deep link only. It redirects to the public landing page; splash is not an entry step.',
  },
  {
    id: 'landing',
    path: '/landing',
    aliases: ['/'],
    title: 'Landing',
    group: 'Entry',
    purpose: 'Public entry point and finished landing page. It introduces the evidence model and offers search plus a direct Browse shop route.',
    implemented: true,
  },
  {
    id: 'onboarding',
    path: '/onboarding',
    title: 'Retired onboarding link',
    group: 'Entry',
    purpose: 'Onboarding was retired. An old bookmark redirects to the finished landing page without rendering the old wizard.',
    implemented: false,
  },
  {
    id: 'sign-in',
    path: '/sign-in',
    title: 'Sign in',
    group: 'Auth',
    purpose: 'Real authentication. Provider selection is pending (OD-02).',
  },
  {
    id: 'sign-up',
    path: '/sign-up',
    title: 'Create account',
    group: 'Auth',
    purpose: 'Account creation with validation. Email verification is an implementation detail.',
  },
  {
    id: 'forgot-password',
    path: '/forgot-password',
    title: 'Forgot password',
    group: 'Auth',
    purpose: 'Initiates the password recovery flow.',
  },
  {
    id: 'verify-code',
    path: '/verify-code',
    title: 'Verify code / OTP',
    group: 'Auth',
    purpose: 'Six-digit code verification. Real delivery is required (email or SMS).',
  },
  {
    id: 'set-password',
    path: '/set-password',
    title: 'Set new password',
    group: 'Auth',
    purpose: 'Password strength validation and confirmation match.',
  },
  {
    id: 'auth-success',
    path: '/auth-success',
    title: 'Auth success',
    group: 'Auth',
    purpose: 'Confirms a successful authentication state.',
  },
  {
    id: 'home',
    path: '/home',
    title: 'Home',
    group: 'Discover',
    purpose:
      'Intent entry, product highlights, and a fleet teaser. Personalized when authenticated.',
    implemented: true,
  },
  {
    id: 'search',
    path: '/search',
    title: 'Search intent',
    group: 'Discover',
    purpose: 'Natural-language input, suggested prompts, and taxonomy shortcuts.',
  },
  {
    id: 'search-results',
    path: '/search-results',
    title: 'Search results',
    group: 'Discover',
    purpose:
      'Reads the query parameter, calls the AI search API, and displays ranked results with match reasons.',
  },
  {
    id: 'assistant',
    path: '/assistant',
    title: 'AI Shopping',
    group: 'Discover',
    purpose:
      'Requirement entry, constraint extraction, and a clarification dialog. Must call the AI validation API.',
  },
  {
    id: 'recommendations',
    path: '/recommendations',
    title: 'Recommendations',
    group: 'Discover',
    purpose: 'Ranked shortlist with match reasons. Scores come from the backend, not frontend JS.',
  },
  {
    id: 'explore',
    path: '/explore',
    title: 'Explore',
    group: 'Discover',
    purpose: 'Editorial and featured content.',
  },
  {
    id: 'categories',
    path: '/categories',
    title: 'Category list',
    group: 'Discover',
    purpose: 'All categories with inventory counts.',
  },
  {
    id: 'category-detail',
    path: '/categories/:slug',
    title: 'Category detail',
    group: 'Discover',
    purpose: 'Product list for a specific category with filtering. An empty state is required.',
    params: ['slug'],
  },
  {
    id: 'hardware',
    path: '/hardware',
    title: 'All hardware',
    group: 'Discover',
    purpose:
      'Full catalog with working filters: type, price, acoustic ceiling, and sort. Filter state comes from the backend query.',
  },
  {
    id: 'product',
    path: '/product/:id',
    title: 'Product dossier',
    group: 'Product',
    purpose:
      'Full product details, specification table, evidence tier badges, and acquisition entry.',
    params: ['id'],
  },
  {
    id: 'product-reviews',
    path: '/product/:id/reviews',
    title: 'Product reviews',
    group: 'Product',
    purpose: 'Verified reviews with a rating breakdown. Submission requires verified ownership.',
    params: ['id'],
  },
  {
    id: 'product-truth',
    path: '/product/:id/truth',
    title: 'Truth & provenance',
    group: 'Product',
    purpose:
      'Four evidence classes — manufacturer record, lab verified, aggregated telemetry, and discarded marketing claim — with visible source citations.',
    params: ['id'],
  },
  {
    id: 'product-alternatives',
    path: '/product/:id/alternatives',
    title: 'Alternatives',
    group: 'Product',
    purpose: 'Products ranked against the same criteria, with an add-to-compare entry.',
    params: ['id'],
  },
  {
    id: 'compare',
    path: '/compare',
    title: 'Compare matrix',
    group: 'Decide',
    purpose:
      'Two-to-four product comparison. The backend provides consistent attribute alignment; missing values are shown explicitly.',
  },
  {
    id: 'compatibility',
    path: '/compatibility',
    title: 'Compatibility graph',
    group: 'Decide',
    purpose:
      'Compatible, conditional, incompatible, and unknown verdicts. Unknown is always shown explicitly.',
  },
  {
    id: 'decision',
    path: '/decision',
    title: 'Legacy decision link',
    group: 'Decide',
    purpose: 'Legacy deep link only. It redirects to Compare, where Help me choose uses the same backend engine.',
  },
  {
    id: 'decision-criteria',
    path: '/decision/criteria',
    title: 'Legacy decision criteria link',
    group: 'Decide',
    purpose: 'Legacy deep link only. Criteria live in the inline Compare interview.',
  },
  {
    id: 'decision-trade-offs',
    path: '/decision/trade-offs',
    title: 'Legacy trade-offs link',
    group: 'Decide',
    purpose: 'Legacy deep link only. Trade-offs are shown with the Compare recommendation.',
  },
  {
    id: 'decision-tco',
    path: '/decision/tco',
    title: 'Legacy total-cost link',
    group: 'Decide',
    purpose: 'Legacy deep link only. No unrecorded cost model is presented.',
  },
  {
    id: 'decision-risk',
    path: '/decision/risk',
    title: 'Legacy risk link',
    group: 'Decide',
    purpose: 'Legacy deep link only. Verification gaps stay visible in Compare.',
  },
  {
    id: 'decision-final',
    path: '/decision/final',
    title: 'Legacy final-decision link',
    group: 'Decide',
    purpose: 'Legacy deep link only. The decision stays inside the comparison surface.',
  },
  {
    id: 'acquire',
    path: '/acquire/:id',
    title: 'Acquisition',
    group: 'Decide',
    purpose:
      'Acquisition bridge, clearly labeled simulated in the prototype. Production purchase flow requires scoping.',
    phase: 'Out of scope initially — requires product decision',
    params: ['id'],
  },
  {
    id: 'own',
    path: '/own',
    title: 'My fleet',
    group: 'Own',
    purpose: 'All user assets with computed aggregate value, status, and grade.',
  },
  {
    id: 'asset',
    path: '/own/:assetId',
    title: 'Asset details',
    group: 'Own',
    purpose: 'Physical device details. Only the current owner can access them.',
    params: ['assetId'],
  },
  {
    id: 'asset-verification',
    path: '/own/:assetId/verification',
    title: 'Verification',
    group: 'Own',
    purpose: 'Verification ledger. Production connects to backend validation records.',
    params: ['assetId'],
  },
  {
    id: 'asset-usage',
    path: '/own/:assetId/usage',
    title: 'Usage & maintenance',
    group: 'Own',
    purpose:
      'Battery and maintenance history from backend usage records — not real-time telemetry.',
    params: ['assetId'],
  },
  {
    id: 'asset-timeline',
    path: '/own/:assetId/timeline',
    title: 'Lifecycle timeline',
    group: 'Own',
    purpose:
      'Append-only event history: factory → purchase → ownership periods → transfers.',
    params: ['assetId'],
  },
  {
    id: 'asset-transfers',
    path: '/own/:assetId/transfers',
    title: 'Transfers & custody',
    group: 'Own',
    purpose: 'Custody periods with masked counterparties and transfer initiation.',
    params: ['assetId'],
  },
  {
    id: 'transfer-dispute',
    path: '/transfer/dispute',
    title: 'Transfer dispute',
    group: 'Own',
    purpose: 'Dispute flow. The backend creates a BlockingCondition on the asset.',
  },
  {
    id: 'sell-new',
    path: '/sell/new',
    title: 'Create listing',
    group: 'Sell',
    purpose:
      'Select an active-custody asset. Ownership is validated by the backend and a draft listing is created.',
  },
  {
    id: 'sell-evidence',
    path: '/sell/:listingId/evidence',
    title: 'Evidence submission',
    group: 'Sell',
    purpose:
      'Category-specific evidence gates, real file upload, and attestation confirmation.',
    params: ['listingId'],
  },
  {
    id: 'sell-manage',
    path: '/sell/manage',
    title: 'Seller listings',
    group: 'Sell',
    purpose: 'All listings with state and evidence progress, from real backend data.',
  },
  {
    id: 'sell-rejected',
    path: '/sell/:listingId/rejected',
    title: 'Listing rejected',
    group: 'Sell',
    purpose: 'Rejection reasons, three remediation paths, and retained listing identity.',
    params: ['listingId'],
  },
  {
    id: 'market',
    path: '/market',
    title: 'Marketplace',
    group: 'Market',
    purpose: 'Available listings with filters, evidence state, and a trust summary.',
  },
  {
    id: 'market-listing',
    path: '/market/:listingId',
    title: 'Listing trust review',
    group: 'Market',
    purpose:
      'Evidence tiers shown to the buyer — seller-reported, submitted, and platform-verified — kept visually distinct. Offer initiation.',
    params: ['listingId'],
  },
  {
    id: 'market-review',
    path: '/market/:listingId/review',
    title: 'Purchase review',
    group: 'Market',
    purpose: 'Price breakdown, terms acknowledgement, and the escrow/custody handshake.',
    params: ['listingId'],
  },
  {
    id: 'docs',
    path: '/docs',
    title: 'Documentation overview',
    group: 'Docs',
    purpose: 'Documentation overview for the implementation surface, with links to the page catalogue, source map, inventory, UX audit, and prototype guide.',
  },
  {
    id: 'docs-page-catalog',
    path: '/docs/page-catalog',
    title: 'Page catalog',
    group: 'Docs',
    purpose: 'Catalogue of every page in the product surface with its route, group, phase, and implementation status.',
  },
  {
    id: 'docs-source-map',
    path: '/docs/source-to-prototype-map',
    title: 'Source map',
    group: 'Docs',
    purpose: 'Traceability map from source specification sections to prototype screens and implemented routes.',
  },
  {
    id: 'docs-source-inventory',
    path: '/docs/source-inventory',
    title: 'Source inventory',
    group: 'Docs',
    purpose: 'Inventory of source documents, evidence, and reference assets used by the implementation.',
  },
  {
    id: 'docs-ux-audit',
    path: '/docs/ux-audit',
    title: 'UX audit',
    group: 'Docs',
    purpose: 'UX audit findings, resolved issues, and open gaps against the frontend specification.',
  },
  {
    id: 'docs-prototype-guide',
    path: '/docs/prototype-guide',
    title: 'Prototype guide',
    group: 'Docs',
    purpose: 'Guide to the Takeaways Viewer prototype: what it demonstrates and what it does not authorise.',
  },
  {
    id: 'not-found',
    path: '/404',
    title: 'Not found',
    group: 'System',
    purpose: 'Unknown-route fallback with navigation recovery.',
    implemented: true,
  },
];

export const internalRoutes: AppRoute[] = [
  {
    id: 'design-system',
    path: '/design-system',
    title: 'Design system',
    group: 'Docs',
    purpose:
      'Living catalogue of the foundation design primitives rebuilt from the Takeaways Viewer visual language.',
    phase: 'Phase 1 — Application foundation',
    implemented: true,
    internal: true,
  },
  {
    id: 'diagnostics',
    path: '/diagnostics',
    title: 'API diagnostics',
    group: 'System',
    purpose:
      'Live frontend-to-backend integration checks, environment configuration, and failure-state evidence.',
    phase: 'Phase 1 — Application foundation',
    implemented: true,
    internal: true,
  },
];

export const allRoutes: AppRoute[] = [...productRoutes, ...internalRoutes];

export const groupOrder: RouteGroup[] = [
  'Entry',
  'Auth',
  'Discover',
  'Product',
  'Decide',
  'Own',
  'Sell',
  'Market',
  'Docs',
  'System',
];

export function routesInGroup(group: RouteGroup): AppRoute[] {
  return productRoutes.filter((route) => route.group === group);
}

export function routePhase(route: AppRoute): string {
  return route.phase ?? groupPlans[route.group].phase;
}

export function routePlan(route: AppRoute): string[] {
  return route.planned ?? groupPlans[route.group].items;
}

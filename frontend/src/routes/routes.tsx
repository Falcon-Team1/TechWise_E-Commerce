import { Fragment, lazy, Suspense } from 'react';
import type { ComponentType } from 'react';
import { Navigate, Route, Routes, useParams } from 'react-router-dom';
import { AppShell } from '../components/layout/AppShell';
import { internalRoutes, productRoutes, type AppRoute } from './catalog';

// Route components are loaded on demand so the initial bundle stays small. Each page becomes its
// own chunk; the shell and router stay in the entry chunk.
const page = <T extends Record<string, unknown>>(loader: () => Promise<T>, name: keyof T) =>
  lazy(async () => {
    const module = await loader();
    return { default: module[name] as ComponentType };
  });

const AccountPage = page(() => import('../pages/AccountPage'), 'AccountPage');
const AdminPage = page(() => import('../pages/AdminPage'), 'AdminPage');
const AssetPage = page(() => import('../pages/AssetPage'), 'AssetPage');
const ComparePage = page(() => import('../pages/ComparePage'), 'ComparePage');
const CompatibilityPage = page(() => import('../pages/CompatibilityPage'), 'CompatibilityPage');
const CartPage = page(() => import('../pages/CartPage'), 'CartPage');
const CreditsPage = page(() => import('../pages/CreditsPage'), 'CreditsPage');
const ReviewCasePage = page(() => import('../pages/ReviewCasePage'), 'ReviewCasePage');
const ReviewerQueuePage = page(() => import('../pages/ReviewerQueuePage'), 'ReviewerQueuePage');
const ForgotPasswordPage = page(() => import('../pages/ForgotPasswordPage'), 'ForgotPasswordPage');
const HardwarePage = page(() => import('../pages/HardwarePage'), 'HardwarePage');
const HomePage = page(() => import('../pages/HomePage'), 'HomePage');
const LandingPage = page(() => import('../pages/LandingPage'), 'LandingPage');
const ListingPage = page(() => import('../pages/ListingPage'), 'ListingPage');
const MarketPage = page(() => import('../pages/MarketPage'), 'MarketPage');
const NotFoundPage = page(() => import('../pages/NotFoundPage'), 'NotFoundPage');
const OrdersPage = page(() => import('../pages/OrdersPage'), 'OrdersPage');
const OwnPage = page(() => import('../pages/OwnPage'), 'OwnPage');
const ProductPage = page(() => import('../pages/ProductPage'), 'ProductPage');
const ProductTruthPage = page(() => import('../pages/ProductTruthPage'), 'ProductTruthPage');
const ResetPasswordPage = page(() => import('../pages/ResetPasswordPage'), 'ResetPasswordPage');
const SearchPage = page(() => import('../pages/SearchPage'), 'SearchPage');
const SellPage = page(() => import('../pages/SellPage'), 'SellPage');
const SignInPage = page(() => import('../pages/SignInPage'), 'SignInPage');

// Development-only surfaces never enter a production bundle: the import.meta.env.DEV branch is
// statically false in `vite build`, so the dynamic import is dropped.
const DesignSystemPage = import.meta.env.DEV
  ? page(() => import('../pages/DesignSystemPage'), 'DesignSystemPage')
  : null;
const DiagnosticsPage = import.meta.env.DEV
  ? page(() => import('../pages/DiagnosticsPage'), 'DiagnosticsPage')
  : null;

/** Resolves a route parameter, then redirects. Used only for legacy deep links. */
function ParamRedirect({ build }: { build: (params: Record<string, string | undefined>) => string }) {
  const params = useParams();
  return <Navigate to={build(params)} replace />;
}

function elementFor(route: AppRoute) {
  switch (route.id) {
    case 'splash':
      // Legacy deep links enter at the public landing page; there is no splash handoff.
      return <Navigate to="/" replace />;
    case 'onboarding':
      // Onboarding was retired. An old bookmark lands on the finished public entry page.
      return <Navigate to="/" replace />;
    case 'landing':
      return <LandingPage />;
    case 'home':
      return <HomePage />;
    case 'not-found':
      return <NotFoundPage />;
    case 'design-system':
      return import.meta.env.DEV && DesignSystemPage ? <DesignSystemPage /> : <Navigate to="/home" replace />;
    case 'diagnostics':
      return import.meta.env.DEV && DiagnosticsPage ? <DiagnosticsPage /> : <Navigate to="/home" replace />;
    case 'search':
    case 'search-results':
      return <SearchPage />;
    case 'hardware':
    case 'categories':
    case 'explore':
      return <HardwarePage />;
    case 'category-detail':
      // The shop page's filter is `?category=`. Redirect the legacy path form so deep links
      // actually select the category instead of silently showing the whole catalogue.
      return (
        <ParamRedirect
          build={(params) => `/hardware?category=${encodeURIComponent(params.slug ?? '')}`}
        />
      );
    case 'sign-up':
      return <Navigate to="/sign-in?mode=register" replace />;
    case 'sign-in':
      return <SignInPage />;
    case 'forgot-password':
      return <ForgotPasswordPage />;
    case 'verify-code':
      // Recovery is an emailed link, not an OTP. Sending an OTP deep link here would be a lie.
      return <Navigate to="/forgot-password" replace />;
    case 'set-password':
      return <ResetPasswordPage />;
    case 'auth-success':
      return <Navigate to="/sign-in" replace />;
    case 'assistant':
    case 'recommendations':
    case 'docs':
    case 'docs-page-catalog':
    case 'docs-source-map':
    case 'docs-source-inventory':
    case 'docs-ux-audit':
    case 'docs-prototype-guide':
      return <Navigate to="/home" replace />;
    case 'product':
      return <ProductPage />;
    case 'product-truth':
      return <ProductTruthPage />;
    case 'product-reviews':
    case 'product-alternatives':
    case 'acquire':
      return <ParamRedirect build={(params) => `/product/${params.id ?? ''}`} />;
    case 'compare':
      return <ComparePage />;
    case 'compatibility':
      return <CompatibilityPage />;
    case 'cart':
    case 'checkout':
      return <CartPage />;
    case 'decision':
    case 'decision-criteria':
    case 'decision-trade-offs':
    case 'decision-tco':
    case 'decision-risk':
    case 'decision-final':
      // Decision support lives inside Compare as "Help me choose"; these paths are legacy links.
      return <Navigate to="/compare" replace />;
    case 'own':
    case 'transfer-dispute':
      return <OwnPage />;
    case 'asset':
      return <AssetPage />;
    case 'asset-verification':
    case 'asset-usage':
    case 'asset-timeline':
    case 'asset-transfers':
      return <ParamRedirect build={(params) => `/own/${params.assetId ?? ''}`} />;
    case 'market':
      return <MarketPage />;
    case 'market-listing':
      return <ListingPage />;
    case 'market-review':
      return <ParamRedirect build={(params) => `/market/${params.listingId ?? ''}`} />;
    case 'sell-manage':
    case 'sell-new':
    case 'sell-evidence':
    case 'sell-rejected':
      return <SellPage />;
    default:
      // Every registered route resolves to a real surface. There is intentionally no
      // "not built yet" screen in the customer application.
      return <Navigate to="/home" replace />;
  }
}

export function AppRoutes() {
  const shellRoutes = productRoutes.filter(
    (route) => route.id !== 'splash' && route.id !== 'onboarding' && route.id !== 'landing',
  );

  return (
    <Suspense fallback={<div role="status" aria-live="polite" style={{ padding: '3rem', textAlign: 'center' }}>Loading page…</div>}>
      <Routes>
      <Route path="/" element={<LandingPage />} />
      <Route path="/landing" element={<LandingPage />} />
      <Route path="/splash" element={<Navigate to="/" replace />} />
      <Route path="/onboarding" element={<Navigate to="/" replace />} />

      <Route element={<AppShell />}>
        <Route path="/cart" element={<CartPage />} />
        <Route path="/checkout" element={<CartPage />} />
        <Route path="/orders" element={<OrdersPage />} />
        <Route path="/credits" element={<CreditsPage />} />
        <Route path="/account" element={<AccountPage />} />
        <Route path="/admin" element={<AdminPage />} />
        {/* The reset email links to /reset-password; /set-password stays as the legacy alias. */}
        <Route path="/reset-password" element={<ResetPasswordPage />} />
        <Route path="/forgot-password" element={<ForgotPasswordPage />} />

        {shellRoutes.map((route) => (
          <Fragment key={route.id}>
            <Route path={route.path} element={elementFor(route)} />
            {route.aliases?.map((alias) => (
              <Route key={alias} path={alias} element={elementFor(route)} />
            ))}
          </Fragment>
        ))}

        {internalRoutes.map((route) => (
          <Route key={route.id} path={route.path} element={elementFor(route)} />
        ))}

        {/* Reviewer surfaces are separate from the customer catalogue and are never linked for
            customers; the backend independently rejects non-reviewer tokens. */}
        <Route path="/review" element={<ReviewerQueuePage />} />
        <Route path="/review/:listingId" element={<ReviewCasePage />} />

        <Route path="*" element={<NotFoundPage />} />
      </Route>
      </Routes>
    </Suspense>
  );
}

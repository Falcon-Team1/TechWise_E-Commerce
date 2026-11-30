import { Fragment } from 'react';
import { Navigate, Route, Routes, useParams } from 'react-router-dom';
import { AppShell } from '../components/layout/AppShell';
import { AssetPage } from '../pages/AssetPage';
import { ComparePage } from '../pages/ComparePage';
import { CompatibilityPage } from '../pages/CompatibilityPage';
import { CartPage } from '../pages/CartPage';
import { CreditsPage } from '../pages/CreditsPage';
import { ReviewCasePage } from '../pages/ReviewCasePage';
import { ReviewerQueuePage } from '../pages/ReviewerQueuePage';
import { DesignSystemPage } from '../pages/DesignSystemPage';
import { DiagnosticsPage } from '../pages/DiagnosticsPage';
import { HardwarePage } from '../pages/HardwarePage';
import { HomePage } from '../pages/HomePage';
import { LandingPage } from '../pages/LandingPage';
import { ListingPage } from '../pages/ListingPage';
import { MarketPage } from '../pages/MarketPage';
import { NotFoundPage } from '../pages/NotFoundPage';
import { OnboardingPage } from '../pages/OnboardingPage';
import { OrdersPage } from '../pages/OrdersPage';
import { OwnPage } from '../pages/OwnPage';
import { ProductPage } from '../pages/ProductPage';
import { ProductTruthPage } from '../pages/ProductTruthPage';
import { SearchPage } from '../pages/SearchPage';
import { SellPage } from '../pages/SellPage';
import { SignInPage } from '../pages/SignInPage';
import { internalRoutes, productRoutes, type AppRoute } from './catalog';

/** Resolves a route parameter, then redirects. Used only for legacy deep links. */
function ParamRedirect({ build }: { build: (params: Record<string, string | undefined>) => string }) {
  const params = useParams();
  return <Navigate to={build(params)} replace />;
}

function elementFor(route: AppRoute) {
  switch (route.id) {
    case 'splash':
      // Legacy deep links enter at the public landing page; there is no splash handoff.
      return <Navigate to="/landing" replace />;
    case 'onboarding':
      return <Navigate to="/onboarding" replace />;
    case 'landing':
      return <LandingPage />;
    case 'home':
      return <HomePage />;
    case 'not-found':
      return <NotFoundPage />;
    case 'design-system':
      return import.meta.env.DEV ? <DesignSystemPage /> : <Navigate to="/home" replace />;
    case 'diagnostics':
      return import.meta.env.DEV ? <DiagnosticsPage /> : <Navigate to="/home" replace />;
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
    case 'verify-code':
    case 'set-password':
    case 'auth-success':
      // There is no server-side password-reset flow. Sending these legacy links to the sign-in
      // form is honest; rendering a reset form that cannot reset anything is not.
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
    <Routes>
      <Route path="/" element={<LandingPage />} />
      <Route path="/landing" element={<LandingPage />} />
      <Route path="/splash" element={<Navigate to="/landing" replace />} />
      <Route path="/onboarding" element={<OnboardingPage />} />

      <Route element={<AppShell />}>
        <Route path="/cart" element={<CartPage />} />
        <Route path="/checkout" element={<CartPage />} />
        <Route path="/orders" element={<OrdersPage />} />
        <Route path="/credits" element={<CreditsPage />} />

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
  );
}

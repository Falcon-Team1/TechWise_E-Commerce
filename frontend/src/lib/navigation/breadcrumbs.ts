import type { Breadcrumb } from '../../components/ui/PageHeader';

const home: Breadcrumb = { label: 'Home', to: '/home' };

function crumbs(...items: Breadcrumb[]): Breadcrumb[] {
  return [home, ...items];
}

/**
 * Builds breadcrumbs from the actual route hierarchy. Only routes that have a real, navigable
 * ancestor list produce crumbs; `/home` itself returns an empty list so the header never reads
 * "Home › Home". Entity pages replace the generic tail with the entity name where they know it.
 */
export function breadcrumbsForPath(pathname: string): Breadcrumb[] {
  const clean = pathname.replace(/\/+$/, '') || '/';
  const segments = clean.split('/').filter(Boolean);
  const [root, second] = segments;

  if (clean === '/' || root === 'home') {
    return [];
  }

  if (root === 'landing' || root === 'splash' || root === 'onboarding') {
    return [];
  }

  if (root === 'hardware' || root === 'categories' || root === 'explore') {
    return crumbs({ label: 'Shop' });
  }

  if (root === 'search' || root === 'search-results') {
    return crumbs({ label: 'Search' });
  }

  if (root === 'product') {
    return segments.includes('truth')
      ? crumbs(
          { label: 'Shop', to: '/hardware' },
          { label: 'Product', to: `/product/${segments[1]}` },
          { label: 'Provenance' },
        )
      : crumbs({ label: 'Shop', to: '/hardware' }, { label: 'Product' });
  }

  if (root === 'compare') {
    return crumbs({ label: 'Compare' });
  }

  if (root === 'compatibility') {
    return crumbs({ label: 'Compatibility' });
  }

  if (root === 'cart' || root === 'checkout') {
    return crumbs({ label: 'Cart' });
  }

  if (root === 'orders') {
    return crumbs({ label: 'Orders' });
  }

  if (root === 'account') {
    return crumbs({ label: 'Account' });
  }

  if (root === 'own') {
    return second
      ? crumbs({ label: 'My products', to: '/own' }, { label: 'Asset' })
      : crumbs({ label: 'My products' });
  }

  if (root === 'market') {
    return second
      ? crumbs({ label: 'Marketplace', to: '/market' }, { label: 'Listing' })
      : crumbs({ label: 'Marketplace' });
  }

  if (root === 'sell') {
    return second
      ? crumbs({ label: 'Sell' }, { label: 'Manage listings' })
      : crumbs({ label: 'Sell' });
  }

  if (root === 'review') {
    return second
      ? crumbs({ label: 'Review queue', to: '/review' }, { label: 'Case' })
      : crumbs({ label: 'Review queue' });
  }

  if (root === 'admin') {
    return crumbs({ label: 'Admin' });
  }

  if (root === 'sign-in') {
    return crumbs({ label: 'Sign in' });
  }

  if (root === 'forgot-password') {
    return crumbs({ label: 'Sign in', to: '/sign-in' }, { label: 'Forgot password' });
  }

  if (root === 'reset-password' || root === 'set-password') {
    return crumbs({ label: 'Sign in', to: '/sign-in' }, { label: 'Reset password' });
  }

  if (root === 'credits') {
    return crumbs({ label: 'Credits' });
  }

  if (root === 'design-system') {
    return crumbs({ label: 'Design system' });
  }

  if (root === 'diagnostics') {
    return crumbs({ label: 'Diagnostics' });
  }

  return crumbs({ label: 'Not found' });
}

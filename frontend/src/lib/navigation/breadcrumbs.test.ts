import { describe, expect, it } from 'vitest';
import { breadcrumbsForPath } from './breadcrumbs';

describe('breadcrumbsForPath', () => {
  it('hides the trail on the home surface and the marketing entry points', () => {
    expect(breadcrumbsForPath('/home')).toEqual([]);
    expect(breadcrumbsForPath('/')).toEqual([]);
    expect(breadcrumbsForPath('/landing')).toEqual([]);
  });

  it('marks the current catalogue surface instead of linking to itself', () => {
    const trail = breadcrumbsForPath('/hardware');
    expect(trail.map((crumb) => crumb.label)).toEqual(['Home', 'Shop']);
    expect(trail.at(-1)?.to).toBeUndefined();
    expect(breadcrumbsForPath('/search').at(-1)?.to).toBeUndefined();
  });

  it('builds navigable ancestors for a product and its provenance page', () => {
    expect(breadcrumbsForPath('/product/42')).toEqual([
      { label: 'Home', to: '/home' },
      { label: 'Shop', to: '/hardware' },
      { label: 'Product' },
    ]);
    expect(breadcrumbsForPath('/product/42/truth')).toEqual([
      { label: 'Home', to: '/home' },
      { label: 'Shop', to: '/hardware' },
      { label: 'Product', to: '/product/42' },
      { label: 'Provenance' },
    ]);
  });

  it('keeps detail routes anchored to their real list page', () => {
    expect(breadcrumbsForPath('/market/7').map((crumb) => crumb.label)).toEqual([
      'Home',
      'Marketplace',
      'Listing',
    ]);
    expect(breadcrumbsForPath('/own/7').map((crumb) => crumb.label)).toEqual([
      'Home',
      'My products',
      'Asset',
    ]);
    expect(breadcrumbsForPath('/sell/manage').at(-1)).toEqual({ label: 'Manage listings' });
  });

  it('never emits a raw identifier as the final label', () => {
    for (const path of ['/product/42', '/market/7', '/own/7', '/review/9']) {
      expect(breadcrumbsForPath(path).at(-1)?.label).not.toMatch(/^\d+$/);
    }
  });
});

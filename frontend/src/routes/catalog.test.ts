import { describe, expect, it } from 'vitest';
import { primaryNav } from './navigation';
import {
  allRoutes,
  groupPlans,
  internalRoutes,
  productRoutes,
  routePhase,
  routePlan,
  routesInGroup,
  type RouteGroup,
} from './catalog';

const expectedGroupCounts: Record<RouteGroup, number> = {
  Entry: 3,
  Auth: 6,
  Discover: 9,
  Product: 4,
  Decide: 9,
  Own: 7,
  Sell: 4,
  Market: 3,
  Docs: 6,
  System: 1,
};

describe('route catalogue', () => {
  it('retains 52 canonical routes, including legacy redirect links', () => {
    expect(productRoutes).toHaveLength(52);
  });

  it('keeps route ids and primary paths unique', () => {
    const ids = new Set(productRoutes.map((route) => route.id));
    const paths = new Set(productRoutes.map((route) => route.path));

    expect(ids.size).toBe(productRoutes.length);
    expect(paths.size).toBe(productRoutes.length);
  });

  it('matches the group counts', () => {
    for (const [group, count] of Object.entries(expectedGroupCounts) as Array<
      [RouteGroup, number]
    >) {
      expect(routesInGroup(group), `group ${group}`).toHaveLength(count);
    }

    expect(Object.values(expectedGroupCounts).reduce((sum, count) => sum + count, 0)).toBe(52);
  });

  it('keeps splash and onboarding as legacy redirects and 404 as a real entry route', () => {
    const splash = productRoutes.find((route) => route.id === 'splash');
    const landing = productRoutes.find((route) => route.id === 'landing');
    const onboarding = productRoutes.find((route) => route.id === 'onboarding');
    const notFound = productRoutes.find((route) => route.id === 'not-found');

    expect(splash?.path).toBe('/splash');
    expect(splash?.implemented).toBeUndefined();
    expect(landing?.aliases).toContain('/');
    expect(onboarding?.path).toBe('/onboarding');
    expect(onboarding?.implemented).toBe(false);
    expect(notFound?.path).toBe('/404');
  });

  it('marks only the real entry surfaces as implemented', () => {
    const implemented = productRoutes.filter((route) => route.implemented).map((route) => route.id);

    // Onboarding was retired; an old bookmark redirects to the finished landing surface.
    expect(implemented).toEqual(['landing', 'home', 'not-found']);
    expect(internalRoutes.map((route) => route.id)).toEqual(['design-system', 'diagnostics']);
    expect(internalRoutes.every((route) => route.internal)).toBe(true);
  });

  it('keeps decision support inside Compare for users', () => {
    const decision = productRoutes.find((route) => route.id === 'decision');

    expect(decision?.implemented).toBeUndefined();
    expect(decision?.purpose).toContain('Compare');
    expect(primaryNav.map((item) => item.to)).not.toContain('/decision');
    expect(primaryNav.map((item) => item.to)).not.toContain('/splash');
  });

  it('gives every route a purpose, a phase, and planned work', () => {
    for (const route of allRoutes) {
      expect(route.purpose.length, route.id).toBeGreaterThan(10);
      expect(routePhase(route).length, route.id).toBeGreaterThan(5);
      expect(routePlan(route).length, route.id).toBeGreaterThan(0);
      expect(route.path.startsWith('/'), route.id).toBe(true);
    }
  });

  it('defines a plan for every group', () => {
    expect(Object.keys(groupPlans)).toHaveLength(10);
  });

  it('uses the route-level phase override when present', () => {
    const acquire = productRoutes.find((route) => route.id === 'acquire');
    expect(acquire).toBeDefined();
    expect(routePhase(acquire!)).toContain('Out of scope');
  });
});

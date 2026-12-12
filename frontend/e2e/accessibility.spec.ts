import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';
import { API } from './helpers';

/**
 * WCAG AA audit of the primary customer surfaces. Only serious and critical violations fail the
 * build; moderate and minor findings are printed so they stay visible without blocking a demo.
 */
const pages: { name: string; path: string }[] = [
  { name: 'landing', path: '/landing' },
  { name: 'home', path: '/home' },
  { name: 'catalogue', path: '/hardware?category=laptops' },
  { name: 'search', path: '/search?q=lightweight%20laptop%20for%20programming' },
  { name: 'compare', path: '/compare' },
  { name: 'marketplace', path: '/market' },
  { name: 'sign in', path: '/sign-in' },
  { name: 'credits', path: '/credits' },
];

test.describe('accessibility (WCAG 2.1 AA)', () => {
  for (const surface of pages) {
    test(`has no serious or critical axe violations on the ${surface.name} page`, async ({
      page,
    }) => {
      await page.goto(surface.path);
      await page.waitForLoadState('networkidle');

      const results = await new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
        .analyze();

      const blocking = results.violations.filter(
        (violation) => violation.impact === 'serious' || violation.impact === 'critical',
      );

      for (const violation of results.violations) {
        console.log(
          `[axe:${violation.impact}] ${surface.name}: ${violation.id} — ${violation.help} (${violation.nodes.length}): ${violation.nodes.map((node) => node.target.join(' ')).join(' | ')}`,
        );
      }

      expect(
        blocking.map((violation) => `${violation.id}: ${violation.help}`),
        `Serious or critical WCAG violations on ${surface.name}`,
      ).toEqual([]);
    });
  }

  test('has no serious or critical axe violations on a product dossier', async ({ page, request }) => {
    const catalogue = await request.get(
      `${API}/api/v1/catalog/products?category=laptops&page=1&pageSize=1`,
    );
    expect(catalogue.ok()).toBeTruthy();
    const body = await catalogue.json();
    const productId = body.items[0].product.productId;

    await page.goto(`/product/${productId}`);
    await page.waitForLoadState('networkidle');

    const results = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
      .analyze();

    const blocking = results.violations.filter(
      (violation) => violation.impact === 'serious' || violation.impact === 'critical',
    );

    for (const violation of results.violations) {
      console.log(
        `[axe:${violation.impact}] product: ${violation.id} — ${violation.help} (${violation.nodes.length}): ${violation.nodes.map((node) => node.target.join(' ')).join(' | ')}`,
      );
    }

    expect(blocking.map((violation) => `${violation.id}: ${violation.help}`)).toEqual([]);
  });
});

import { expect, test } from '@playwright/test';
import { API } from './helpers';

/**
 * Closeout acceptance journeys for the newly imported categories, the one-submission discovery
 * view, and the strict operator chain. These run against the owner's real LocalDB storefront.
 */

const newCategories = [
  { code: 'books', heading: 'Books', sample: 'The Shining', money: 'US$' },
  { code: 'beauty', heading: 'Beauty & Makeup', sample: 'Niacinamide', money: '£' },
  { code: 'home_kitchen', heading: 'Home & Kitchen', sample: 'IKEA 365+', money: '£' },
  { code: 'sports_outdoor', heading: 'Sports & Outdoor', sample: 'Yoga Mat', money: 'US$' },
];

test.describe('closeout catalogue', () => {
  test('each newly imported category shows ten products with real images and its native currency', async ({
    page,
    request,
  }) => {
    for (const category of newCategories) {
      const response = await request.get(
        `${API}/api/v1/catalog/products?category=${category.code}&page=1&pageSize=50`,
      );
      expect(response.ok(), category.code).toBeTruthy();
      const body = await response.json();
      expect(body.total, category.code).toBeGreaterThanOrEqual(10);

      await page.goto(`/hardware?category=${category.code}`);
      await expect(page.getByRole('heading', { name: category.heading })).toBeVisible();

      await expect
        .poll(() => page.locator('article').count(), { message: `${category.code} cards` })
        .toBeGreaterThanOrEqual(10);

      const productNames = await page.locator('article h3').allTextContents();
      expect(productNames.join(' '), category.code).toContain(category.sample);

      const firstImage = page.locator('article img').first();
      await firstImage.scrollIntoViewIfNeeded();
      await expect
        .poll(
          () =>
            firstImage.evaluate(
              (image) => (image as HTMLImageElement).complete && (image as HTMLImageElement).naturalWidth > 0,
            ),
          { message: `${category.code} image loads` },
        )
        .toBe(true);

      const pageText = (await page.locator('main').textContent()) ?? '';
      expect(pageText, category.code).toContain(category.money);
    }
  });

  test('switching category clears the previous brand and specification from URL and request', async ({
    page,
  }) => {
    await page.goto('/hardware?category=laptops&brand=Lenovo&attr=ram_gb:min:16');
    await expect(page.getByLabel('Active filters')).toBeVisible();

    await page.getByRole('button', { name: /^Books/ }).click();

    await expect(page).toHaveURL(/category=books/);
    const url = new URL(page.url());
    expect(url.searchParams.getAll('brand')).toEqual([]);
    expect(url.searchParams.getAll('attr')).toEqual([]);
    await expect(page.getByLabel('Active filters')).toHaveCount(0);
  });

  test('strict RAM comparison excludes the boundary while the inclusive legacy operator keeps it', async ({
    page,
    request,
  }) => {
    const inclusive = await request.get(
      `${API}/api/v1/catalog/products?category=laptops&attr=ram_gb:gte:16&pageSize=50`,
    );
    const strict = await request.get(
      `${API}/api/v1/catalog/products?category=laptops&attr=ram_gb:gt:16&pageSize=50`,
    );
    expect(inclusive.ok()).toBeTruthy();
    expect(strict.ok()).toBeTruthy();

    const inclusiveBody = await inclusive.json();
    const strictBody = await strict.json();
    const inclusiveIds = new Set(
      inclusiveBody.items.map((item: { product: { productId: string } }) => item.product.productId),
    );
    const strictIds = strictBody.items.map(
      (item: { product: { productId: string } }) => item.product.productId,
    );

    expect(inclusiveBody.total).toBeGreaterThan(strictBody.total);
    for (const id of strictIds) {
      expect(inclusiveIds.has(id)).toBe(true);
    }

    await page.goto('/hardware?category=laptops');
    await page.getByLabel('Memory (RAM) minimum').fill('16');
    await expect(page).toHaveURL(/ram_gb%3Amin%3A16|ram_gb:min:16/);

    await page.getByLabel('Memory (RAM) operator').selectOption('gt');
    await expect(page).toHaveURL(/ram_gb%3Agt%3A16|ram_gb:gt:16/);
    await expect(page.getByLabel('Active filters')).toContainText('Memory (RAM): > 16 GB');
    await expect
      .poll(() => page.locator('article').count())
      .toBe(strictBody.total);
  });

  test('an exact product name is a zero-AI catalogue lookup', async ({ page, request }) => {
    const response = await request.post(`${API}/api/v1/search`, {
      data: { text: 'The Shining', page: 1, pageSize: 20 },
    });
    expect(response.ok()).toBeTruthy();
    const body = await response.json();
    expect(body.executedBy).toBe('deterministic-backend+exact-match');
    expect(body.results.total).toBe(1);
    expect(body.discovery).toBeNull();

    await page.goto('/search');
    await page.getByRole('searchbox', { name: 'Search requirements' }).fill('The Shining');
    await page.getByRole('main').getByRole('button', { name: 'Search' }).click();

    await expect(page.getByText(/Exact catalogue lookup/)).toBeVisible();
    await expect(page.getByRole('heading', { name: '1 matching product' })).toBeVisible();
    await expect(page.getByText(/AI-interpreted/)).toHaveCount(0);
  });

  test('the Arabic student request from the landing returns balanced and specialist groups', async ({
    page,
  }) => {
    await page.goto('/');
    await page
      .getByRole('searchbox', { name: 'Search products in plain language' })
      .fill('أنا طالب جامعة، باخد اللاب معايا المحاضرات كل يوم وبتنقل بيه كتير، وفي نفس الوقت بلعب ألعاب وعايز حاجة مناسبة للاتنين.');
    await page.getByRole('main').getByRole('button', { name: 'Search' }).click();

    await expect(page).toHaveURL(/\/search-results\?q=/);
    await expect(
      page.getByRole('heading', { name: /^\d+ matching products?$/ }),
    ).toBeVisible({ timeout: 45_000 });
    await expect(page.getByText(/Needs read from your request:/)).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Best overall matches' })).toBeVisible();
    await expect(page.getByText('Best For').first()).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Specialist alternatives' })).toBeVisible();
  });

  test('the Arabic headphone budget names headphones and explains the EGP limitation honestly', async ({
    page,
    request,
  }) => {
    const response = await request.post(`${API}/api/v1/search`, {
      data: { text: 'عايز سماعات عازلة للضوضاء بميزانية 2000 جنيه', page: 1, pageSize: 20 },
    });
    expect(response.ok()).toBeTruthy();
    const body = await response.json();

    expect(body.interpretation.requirements.categoryCode).toBe('headphones');
    expect(body.interpretation.requirements.requiresNoiseCancelling).not.toBe(true);
    expect(body.interpretation.requirements.minPrice).toBeNull();
    expect(body.interpretation.requirements.maxPrice).toBeNull();
    expect(body.discovery.note ?? '').toMatch(/EGP/i);
    expect(body.discovery.note ?? '').toMatch(/preference/i);
    expect(body.results.total).toBeGreaterThan(0);

    await page.goto('/search?q=' + encodeURIComponent('عايز سماعات عازلة للضوضاء بميزانية 2000 جنيه'));
    await expect(
      page.getByRole('heading', { name: /^\d+ matching products?$/ }),
    ).toBeVisible({ timeout: 45_000 });
    await expect(page.getByText(/You asked for EGP/)).toBeVisible();
  });
});

test.describe('landing closeout', () => {
  test('mobile keeps search usable and drops Storefront and How it works', async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await page.goto('/');

    await expect(page.getByRole('heading', { name: /Know what you buy/i })).toBeVisible();
    await expect(page.getByRole('searchbox', { name: 'Search products in plain language' })).toBeVisible();
    const landingNav = page.getByRole('navigation', { name: 'Landing navigation' });
    await expect(landingNav.getByRole('link', { name: /^Storefront$/ })).toHaveCount(0);
    await expect(landingNav.getByRole('link', { name: /How it works/ })).toHaveCount(0);
    await expect(landingNav.getByRole('link', { name: 'Second life' })).toBeVisible();
    await expect(landingNav.getByRole('link', { name: 'Sign in' })).toBeVisible();
    await expect(landingNav.getByRole('link', { name: /Browse shop/ })).toBeVisible();
  });
});

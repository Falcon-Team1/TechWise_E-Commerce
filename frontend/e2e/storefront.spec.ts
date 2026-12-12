import { expect, test, type APIRequestContext } from '@playwright/test';
import {
  API,
  PASSWORD,
  readLatestResetLink,
  register,
  uniqueEmail,
} from './helpers';

/**
 * Public storefront journeys over real HTTP: entry, registration, AI-intent search, catalogue
 * filters, product truth, comparison, and the emailed password-recovery link. Everything runs
 * against the seeded electronics catalogue; live non-electronics products are DATA-BLOCKED.
 */
test.describe('public storefront', () => {
  test('landing leads into the shop with the shell', async ({ page }) => {
    await page.goto('/landing');

    await expect(page.getByRole('heading', { name: /Know what you buy/i })).toBeVisible();
    await page.getByRole('link', { name: /Browse shop/i }).first().click();

    await expect(page).toHaveURL(/\/hardware/);
    await expect(page.getByRole('heading', { name: 'All products' })).toBeVisible();
  });

  test('creates an account through the real registration form', async ({ page }) => {
    const email = uniqueEmail('register');

    await page.goto('/sign-in');
    await page.getByRole('button', { name: 'Create an account' }).click();
    await expect(page.getByRole('heading', { name: 'Create your account' })).toBeVisible();

    await page.getByLabel('Email').fill(email);
    await page.getByLabel('Name').fill('Phase Ten Buyer');
    await page.getByLabel(/^Password/).fill(PASSWORD);
    await page.getByLabel('Confirm password').fill(PASSWORD);
    await page.getByRole('checkbox').check();
    await page.getByRole('button', { name: 'Create account' }).click();

    await expect(page).toHaveURL(/\/home$/, { timeout: 20_000 });
  });

  test('interprets a search sentence and keeps the structured requirements visible', async ({
    page,
  }) => {
    await page.goto('/search');

    await page
      .getByRole('searchbox', { name: 'Search requirements' })
      .fill('lightweight laptop for programming with 16 GB of RAM under 60000 EGP');
    await page.getByRole('main').getByRole('button', { name: 'Search' }).click();

    await expect(page.getByText('Structured requirements')).toBeVisible({ timeout: 40_000 });
    await expect(
      page.getByRole('heading', { name: /^\d+ matching products?$/ }),
    ).toBeVisible({ timeout: 45_000 });
    // Either an AI plan or the deterministic fallback ran; both are honest, catalogue-validated.
    await expect(
      page.getByText(/AI-interpreted, catalogue-validated|Interpreted deterministically/i),
    ).toBeVisible();
  });

  test('filters the catalogue by category and brand from declared attributes', async ({ page }) => {
    await page.goto('/hardware');

    await expect(page.getByRole('heading', { name: 'All products' })).toBeVisible();
    await page.getByRole('button', { name: /Laptops/ }).click();

    await expect(page).toHaveURL(/category=laptops/);
    await expect(page.getByRole('heading', { name: 'Laptops' })).toBeVisible();

    const brandGroup = page.getByRole('group', { name: 'Brand' });
    await expect(brandGroup).toBeVisible();
    await brandGroup.getByRole('checkbox').first().click();

    await expect(page).toHaveURL(/brand=/);
    await expect(page.getByLabel('Active filters')).toBeVisible();
    await expect(page.getByRole('button', { name: /Clear filters/ })).toBeVisible();
  });

  test('opens a product dossier with recorded truth and provenance', async ({ page }) => {
    await page.goto('/hardware?category=laptops');

    await page.locator('article h3 a').first().click();

    await expect(page).toHaveURL(/\/product\//);
    await expect(page.getByRole('heading', { name: 'Specifications' })).toBeVisible();
    await expect(page.getByRole('link', { name: /Provenance/ })).toBeVisible();

    await page.getByRole('link', { name: /Provenance/ }).click();
    await expect(page.getByRole('heading', { name: /Product truth layer/i })).toBeVisible();
  });

  test('compares two products and saves the comparison to the account', async ({ page, request }) => {
    const email = uniqueEmail('compare');
    const session = await register(request, email);

    await page.addInitScript(
      ([key, value]) => window.sessionStorage.setItem(key, value),
      ['techwise.session', JSON.stringify(session)],
    );

    await page.goto('/hardware?category=laptops');
    await page.getByRole('button', { name: 'Compare', exact: true }).first().click();
    await page.getByRole('button', { name: 'Compare', exact: true }).first().click();

    await page.goto('/compare');
    await expect(page.getByText(/2 products side by side/)).toBeVisible();

    await page.getByRole('button', { name: 'Save comparison' }).click();
    const dialog = page.getByRole('dialog', { name: 'Save this comparison' });
    await expect(dialog).toBeVisible();
    await dialog.getByLabel('Saved comparison name').fill('Phase 10 shortlist');
    await dialog.getByRole('button', { name: 'Save comparison' }).click();

    await expect(page.getByText(/Saved .*Phase 10 shortlist.* to your account/i)).toBeVisible({
      timeout: 20_000,
    });
  });

  test('recovers a password through the development email outbox', async ({ page, request }) => {
    const email = uniqueEmail('reset');
    await register(request, email);
    const newPassword = 'Phase10-Recovered-pass1';

    await page.goto('/forgot-password');
    await page.getByLabel('Email').fill(email);
    await page.getByRole('button', { name: 'Send reset link' }).click();

    await expect(page.getByText(/Request accepted/i)).toBeVisible({ timeout: 20_000 });

    const link = readLatestResetLink(email);
    await page.goto(link);

    await expect(page.getByRole('heading', { name: 'Set a new password' })).toBeVisible();
    await page.getByLabel('New password', { exact: true }).fill(newPassword);
    await page.getByLabel('Confirm new password').fill(newPassword);
    await page.getByRole('button', { name: 'Save new password' }).click();

    await expect(page.getByRole('heading', { name: 'Password changed' })).toBeVisible({
      timeout: 20_000,
    });

    // The new password works, and the old one no longer does.
    expect(await canSignIn(request, email, newPassword)).toBe(true);
    expect(await canSignIn(request, email, PASSWORD)).toBe(false);

    // The reset link is single-use: reopening it must be rejected.
    await page.goto(link);
    await expect(page.getByText('This link has expired or was already used')).toBeVisible({
      timeout: 20_000,
    });
  });
});

async function canSignIn(
  request: APIRequestContext,
  email: string,
  password: string,
): Promise<boolean> {
  const response = await request.post(`${API}/api/v1/auth/sign-in`, {
    data: { email, password },
  });

  return response.ok();
}

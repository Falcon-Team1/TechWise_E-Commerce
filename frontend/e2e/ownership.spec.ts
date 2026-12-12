import { expect, test } from '@playwright/test';
import { register, uniqueEmail } from './helpers';

/**
 * Buyer journey: catalogue → cart → simulated online payment → order → ownership → asset
 * lifecycle. All facts come from the API; the browser never decides payment or ownership.
 */
test.describe('ownership journey', () => {
  test('buys a catalogue laptop, receives ownership, and opens its lifecycle record', async ({
    page,
    request,
  }) => {
    const email = uniqueEmail('buyer');
    const session = await register(request, email);

    await page.addInitScript(
      ([key, value]) => window.sessionStorage.setItem(key, value),
      ['techwise.session', JSON.stringify(session)],
    );

    await page.goto('/hardware?category=laptops');
    const firstCard = page.locator('article').first();
    const productName = (await firstCard.locator('h3').innerText()).trim();

    await firstCard.getByRole('button', { name: 'Add to cart' }).click();
    await expect(firstCard.getByRole('button', { name: 'Added' })).toBeVisible();

    await page.goto('/cart');
    await expect(page.getByRole('heading', { name: 'Cart' })).toBeVisible();
    await expect(page.getByText(productName).first()).toBeVisible();

    await page.getByLabel('Delivery address').fill('12 Phase Ten Street, Cairo, Egypt');
    await page.getByRole('button', { name: 'Place order' }).click();

    await expect(page.getByText(/is paid/i)).toBeVisible({ timeout: 30_000 });

    await page.goto('/orders');
    await expect(page.getByRole('heading', { name: 'Orders and receipts' })).toBeVisible();
    await expect(page.getByText(/Order /).first()).toBeVisible();

    await page.goto('/own');
    await expect(page.getByRole('heading', { name: 'My products' })).toBeVisible();
    await expect(page.getByRole('link', { name: productName })).toBeVisible();

    await page.getByRole('link', { name: productName }).click();
    await expect(page.getByRole('heading', { name: 'Event timeline' })).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Recorded usage' })).toBeVisible();
    await expect(page.getByText(/Ownership|ownership/).first()).toBeVisible();
  });

  test('guards the buyer surfaces for a signed-out visitor', async ({ page }) => {
    await page.goto('/orders');
    await expect(page.getByText('Sign in to see your orders')).toBeVisible();

    await page.goto('/own');
    await expect(page.getByText('Sign in to see your products')).toBeVisible();

    await page.goto('/cart');
    await expect(page.getByText('Sign in to use your cart')).toBeVisible();
  });
});

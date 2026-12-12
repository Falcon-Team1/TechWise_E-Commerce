import { expect, test } from '@playwright/test';
import {
  checkoutFirstLaptop,
  grantRole,
  register,
  signIn,
  uniqueEmail,
} from './helpers';

// 1x1 transparent PNG. The storage layer verifies the real signature bytes, not the extension.
const PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==',
  'base64',
);

/**
 * Full electronics second-life journey: an owner lists a purchased laptop, uploads the evidence its
 * category requires, a reviewer accepts it and records eligibility, the owner publishes, and a
 * second buyer completes the purchase and receives ownership.
 *
 * Non-electronics categories are absent because live products for them are DATA-BLOCKED.
 */
test.describe('second-life marketplace journey', () => {
  test('lists, reviews, publishes, and transfers a laptop with category evidence', async ({
    page,
    request,
  }) => {
    const sellerEmail = uniqueEmail('seller');
    const seller = await register(request, sellerEmail);
    const purchase = await checkoutFirstLaptop(request, seller);
    const title = `Phase 10 e2e laptop ${Date.now()}`;

    await page.addInitScript(
      ([key, value]) => window.sessionStorage.setItem(key, value),
      ['techwise.session', JSON.stringify(seller)],
    );

    // --- Seller creates the draft -------------------------------------------------------------
    await page.goto('/sell/new');
    await expect(page.getByRole('heading', { name: 'Seller workspace' })).toBeVisible();
    await page.getByLabel('Asset', { exact: true }).selectOption(purchase.assetId);
    await page.getByLabel('Listing title').fill(title);
    await page.getByLabel(/Asking price/).fill('31000');
    await page.getByLabel('Condition you report').selectOption('VeryGood');
    await page
      .getByLabel('Condition notes (seller-provided)')
      .fill('Light wear on the lid; original charger included.');
    await page.getByRole('button', { name: 'Create draft' }).click();

    await expect(page.getByText(/Draft created for/)).toBeVisible({ timeout: 20_000 });

    const listingRow = page.locator('li').filter({ hasText: title });
    await expect(listingRow).toBeVisible();
    await listingRow.getByRole('button', { name: 'Submit for review' }).click();
    await expect(page.getByText('Submitted for eligibility review.')).toBeVisible();

    // --- Seller uploads the two evidence types the laptop policy requires ---------------------
    await expect(listingRow.getByLabel('Evidence type')).toBeVisible();
    await listingRow.getByLabel('Evidence type').selectOption('ItemPhoto');
    await listingRow.getByLabel(/Evidence file/).setInputFiles({
      name: 'item-photo.png',
      mimeType: 'image/png',
      buffer: PNG,
    });
    await expect(page.getByText(/Uploaded item-photo\.png as/i)).toBeVisible({
      timeout: 20_000,
    });

    await listingRow.getByLabel('Evidence type').selectOption('SerialPhoto');
    await listingRow.getByLabel(/Evidence file/).setInputFiles({
      name: 'serial-photo.png',
      mimeType: 'image/png',
      buffer: PNG,
    });
    await expect(page.getByText(/Uploaded serial-photo\.png as/i)).toBeVisible({
      timeout: 20_000,
    });

    // --- Reviewer accepts evidence, records the platform assessment, and runs eligibility ------
    const reviewerEmail = uniqueEmail('reviewer');
    await register(request, reviewerEmail);
    grantRole(reviewerEmail, 'Reviewer');
    const reviewer = await signIn(request, reviewerEmail);
    expect(reviewer.user.roles).toContain('Reviewer');

    const reviewerPage = await page.context().newPage();
    await reviewerPage.addInitScript(
      ([key, value]) => window.sessionStorage.setItem(key, value),
      ['techwise.session', JSON.stringify(reviewer)],
    );
    await reviewerPage.goto('/review');

    const queued = reviewerPage.locator('tr').filter({ hasText: title });
    await expect(queued).toBeVisible({ timeout: 20_000 });
    await queued.getByRole('link', { name: /Review/ }).click();

    await expect(reviewerPage.getByRole('heading', { name: 'Evidence submissions' })).toBeVisible();
    const acceptButtons = reviewerPage.getByRole('button', { name: 'Accepted' });
    const acceptCount = await acceptButtons.count();
    expect(acceptCount).toBeGreaterThanOrEqual(2);
    for (let index = acceptCount - 1; index >= 0; index -= 1) {
      await acceptButtons.nth(index).click();
    }

    await expect(async () => {
      expect(await reviewerPage.getByText('Accepted', { exact: true }).count()).toBeGreaterThanOrEqual(
        2,
      );
    }).toPass({ timeout: 20_000 });

    await reviewerPage.getByRole('button', { name: 'Record platform assessment' }).click();
    await expect(reviewerPage.getByText(/Platform condition assessment recorded/i)).toBeVisible();

    await reviewerPage.getByRole('button', { name: 'Run eligibility assessment' }).click();
    await expect(reviewerPage.getByText('Eligibility outcome: Eligible.')).toBeVisible({
      timeout: 20_000,
    });

    // --- Seller publishes the eligible listing ------------------------------------------------
    await page.goto('/sell/new');
    const eligibleRow = page.locator('li').filter({ hasText: title });
    await expect(eligibleRow.getByRole('button', { name: 'Publish listing' })).toBeVisible({
      timeout: 20_000,
    });
    await eligibleRow.getByRole('button', { name: 'Publish listing' }).click();
    await expect(page.getByText('Published to the second-life market.')).toBeVisible();

    // --- A second buyer purchases the listing and receives ownership ---------------------------
    const buyerEmail = uniqueEmail('market-buyer');
    const buyer = await register(request, buyerEmail);
    const buyerPage = await page.context().newPage();
    await buyerPage.addInitScript(
      ([key, value]) => window.sessionStorage.setItem(key, value),
      ['techwise.session', JSON.stringify(buyer)],
    );

    await buyerPage.goto('/market');
    await expect(buyerPage.getByRole('heading', { name: 'Second-life marketplace' })).toBeVisible();
    await buyerPage.getByRole('link', { name: title }).click();

    await buyerPage.getByLabel('Delivery address').fill('48 Second Life Road, Cairo, Egypt');
    await buyerPage.getByRole('button', { name: 'Buy this product' }).click();

    await expect(buyerPage.getByRole('heading', { name: 'This product is now yours' })).toBeVisible({
      timeout: 30_000,
    });

    await buyerPage.getByRole('link', { name: 'View my products' }).click();
    await expect(buyerPage.getByRole('heading', { name: 'My products' })).toBeVisible();
  });

  test('an administrator can grant Reviewer access and sees the audit entry', async ({
    page,
    request,
  }) => {
    const targetEmail = uniqueEmail('target');
    await register(request, targetEmail);

    const adminEmail = uniqueEmail('admin');
    await register(request, adminEmail);
    grantRole(adminEmail, 'Administrator');
    const admin = await signIn(request, adminEmail);

    await page.addInitScript(
      ([key, value]) => window.sessionStorage.setItem(key, value),
      ['techwise.session', JSON.stringify(admin)],
    );

    await page.goto('/admin');
    await expect(page.getByRole('heading', { name: 'Roles and access' })).toBeVisible();

    await page.getByLabel('Email address').fill(targetEmail);
    await page.getByRole('search').filter({ has: page.getByLabel('Email address') }).getByRole('button', { name: 'Search' }).click();

    const row = page.locator('tr').filter({ hasText: targetEmail });
    await expect(row).toBeVisible({ timeout: 20_000 });
    await row.getByRole('button', { name: 'Grant Reviewer' }).click();

    await expect(page.getByText(`Granted Reviewer for ${targetEmail}.`)).toBeVisible({
      timeout: 20_000,
    });
    await expect(page.getByRole('heading', { name: 'Recent role changes' })).toBeVisible();
    await expect(page.locator('table').last().getByText(targetEmail)).toBeVisible();
  });
});

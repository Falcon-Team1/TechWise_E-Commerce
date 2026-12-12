import { chromium } from 'playwright';
import { writeFile } from 'node:fs/promises';

const APP = 'http://localhost:5173';
const API = 'http://localhost:5080';
const out = 'D:/Projects/DEPI-Round5-Project/TechWise Web Application/docs/agent-progress/demo-sprint';
const PASSWORD = 'Phase10-E2E-pass!';

const unique = (prefix) => `g.${prefix}.${Date.now()}@techwise.test`;

const register = async (email) => {
  const response = await fetch(`${API}/api/v1/auth/register`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email, displayName: 'Acceptance Person', password: PASSWORD }),
  });
  if (!response.ok) throw new Error(`register ${response.status}: ${await response.text()}`);
  return response.json();
};

const browser = await chromium.launch({ headless: true });
const errors = [];
const attach = (page) => {
  page.on('pageerror', (error) => errors.push('pageerror: ' + error.message));
  page.on('console', (message) => {
    if (message.type() === 'error') errors.push('console: ' + message.text());
  });
};

const shoot = (page, name) => page.screenshot({ path: `${out}/${name}.png`, fullPage: true });

const catalogue = await (
  await fetch(`${API}/api/v1/catalog/products?category=laptops&pageSize=50&currency=GBP`)
).json();
const laptops = catalogue.items.map((item) => item.product);
const laptop = laptops.find((product) => product.name.includes('MSI Cyborg 14'));

const headphoneCatalogue = await (
  await fetch(`${API}/api/v1/catalog/products?category=headphones&pageSize=50&currency=GBP`)
).json();
let offerProduct = null;

for (const item of headphoneCatalogue.items) {
  const response = await fetch(`${API}/api/v1/catalog/products/${item.product.productId}/offers`);
  if (response.ok && (await response.json()).length > 0) {
    offerProduct = item.product;
    break;
  }
}

const result = {
  generatedAt: new Date().toISOString(),
  journeys: {},
  consoleErrors: errors,
};

// ---------------- Journey 1: guest search ----------------
{
  const page = await browser.newPage({ viewport: { width: 1440, height: 1000 } });
  attach(page);
  await page.goto(`${APP}/home`, { waitUntil: 'networkidle' });
  const hero = page.locator('section[aria-labelledby="home-title"]');
  await hero.getByRole('searchbox', { name: /search products/i }).fill('Apple AirPods 3rd Gen');
  const response = page.waitForResponse(
    (candidate) => candidate.url().includes('/api/v1/search') && candidate.request().method() === 'POST',
    { timeout: 90_000 },
  );
  await hero.getByRole('button', { name: /^search$/i }).click();
  const searchResponse = await response;
  await page.waitForURL(/search-results/, { timeout: 20_000 });
  await page.waitForTimeout(800);
  const searched = await page.locator('body').innerText();
  await page.locator('a[href^="/product/"]').first().click();
  await page.waitForURL(/\/product\//, { timeout: 20_000 });
  await page.waitForLoadState('networkidle');
  await page.waitForTimeout(600);
  const productTitle = await page.locator('h1').first().innerText();
  await page.goBack({ waitUntil: 'networkidle' });
  await page.waitForTimeout(900);
  const restoredUrl = page.url();

  await page.goto(`${APP}/search-results?q=laptop%20under%20100`, { waitUntil: 'networkidle' });
  await page.waitForTimeout(1200);
  const emptyText = await page.locator('body').innerText();

  result.journeys.guestSearch = {
    searchStatus: searchResponse.status(),
    resultsMatch: searched.includes('AirPods 3rd Gen'),
    productTitle,
    backUrl: restoredUrl.includes('q=Apple') ? 'query-restored' : restoredUrl,
    emptyState:
      /Nothing satisfies every requirement/i.test(emptyText) &&
      (await page.locator('a[href^="/product/"]').count()) === 0,
  };
  await shoot(page, 'package-g-search-empty-1440');
  await page.close();
}

// ---------------- Journey 2: signed-in decision ----------------
{
  const email = unique('decision');
  const session = await register(email);
  const context = await browser.newContext({ viewport: { width: 1440, height: 1200 } });
  await context.addInitScript(
    ([key, value]) => window.sessionStorage.setItem(key, value),
    ['techwise.session', JSON.stringify(session)],
  );
  const page = await context.newPage();
  attach(page);

  await page.goto(`${APP}/hardware?category=laptops`, { waitUntil: 'networkidle' });
  await page.getByRole('button', { name: 'Compare', exact: true }).first().click();
  await page.getByRole('button', { name: 'Compare', exact: true }).first().click();
  await page.goto(`${APP}/compare`, { waitUntil: 'networkidle' });
  await page.getByText(/2 products side by side/).waitFor({ timeout: 20_000 });

  await page.getByRole('button', { name: 'Start guided choice' }).click();
  await page.getByText(/Question \d+ of \d+/).waitFor({ timeout: 90_000 });
  const showRecommendation = page.getByRole('button', { name: 'Show my recommendation' });

  for (let step = 0; step < 20; step += 1) {
    if (await showRecommendation.isEnabled().catch(() => false)) break;

    const options = page.locator('[class*="optionGrid"] button');
    const next = page.getByRole('button', { name: 'Next question' });

    if ((await options.count()) > 0) {
      const optionCount = await options.count();

      for (let index = 0; index < optionCount; index += 1) {
        if (await next.isEnabled().catch(() => false)) break;
        if (await showRecommendation.isEnabled().catch(() => false)) break;
        await options.nth(index).click();
        await page.waitForTimeout(200);
      }
    }

    if (await showRecommendation.isEnabled().catch(() => false)) break;

    if (await next.isEnabled().catch(() => false)) {
      await next.click();
      await page.waitForTimeout(300);
    } else {
      await page.waitForTimeout(400);
    }
  }

  if (await showRecommendation.isEnabled().catch(() => false)) {
    await showRecommendation.click();
  }

  try {
    await page.locator('[class*="resultCard"]').waitFor({ timeout: 120_000 });
  } catch {
    const assistant = await page.locator('[class*="assistant"]').first().innerText().catch(() => '');
    await shoot(page, 'package-g-decision-debug-1440');
    throw new Error(`Help me choose did not reach a result. Assistant text: ${assistant.slice(0, 1500)}`);
  }
  await page.waitForTimeout(600);
  const resultText = await page.locator('[class*="resultCard"]').first().innerText();
  const badge = await page.locator('[class*="badge"]').filter({ hasText: /AI|Deterministic/ }).first().innerText().catch(() => '');

  const savedName = `Acceptance shortlist ${Date.now()}`;
  await page.getByRole('button', { name: 'Save comparison' }).first().click();
  const dialog = page.getByRole('dialog', { name: 'Save this comparison' });
  await dialog.getByLabel('Saved comparison name').fill(savedName);
  await dialog.getByRole('button', { name: 'Save comparison' }).click();
  await page.getByText(new RegExp(`Saved .*${savedName}`)).waitFor({ timeout: 20_000 });

  await page.reload({ waitUntil: 'networkidle' });
  await page.goto(`${APP}/account`, { waitUntil: 'networkidle' });
  await page.waitForTimeout(1000);
  const accountText = await page.locator('body').innerText();

  result.journeys.signedInDecision = {
    email,
    recommendationBadge: badge,
    hasExplanation: /fit score/i.test(resultText) && /ranked shortlist/i.test(resultText),
    resultExcerpt: resultText.split('\n').slice(0, 8),
    aiOrDeterministic: /AI|Deterministic/.test(badge),
    savedName,
    savedAfterRefresh: accountText.includes(savedName),
    sessionVisible: await page.getByText('Acceptance Person', { exact: false }).count() > 0,
  };
  await shoot(page, 'package-g-account-decision-1440');
  await page.close();
  await context.close();
}

// ---------------- Journey 3: single-product fit ----------------
{
  const page = await browser.newPage({ viewport: { width: 1440, height: 1200 } });
  attach(page);
  await page.goto(`${APP}/product/${laptop.productId}`, { waitUntil: 'networkidle' });
  await page.getByRole('button', { name: /Is this right for me\?/ }).click();
  await page.getByText('How much memory do you need?').waitFor({ timeout: 30_000 });
  await page.getByLabel(/How much memory do you need/).selectOption('min_16');
  await page.getByLabel(/How much storage do you need/).selectOption('min_512');
  await page.getByLabel(/What is the smallest screen/).selectOption('min_14');
  await page.getByLabel(/Will you carry it every day/).selectOption('max_2kg');
  await page.getByLabel(/What is the most you want to pay/).fill('2000');
  await page.getByRole('button', { name: 'Check the fit' }).click();
  const fitRoot = page.locator('[data-testid="product-fit-result"]');
  await fitRoot.waitFor({ timeout: 30_000 });
  await page.waitForTimeout(800);
  const before = await fitRoot.innerText();

  await page.getByLabel(/Will you carry it every day/).selectOption('max_1_5kg');
  await page.getByText('Your answers changed').waitFor({ timeout: 15_000 });
  await page.getByRole('button', { name: 'Update result' }).click();
  await page.getByText('Does not meet a must-have', { exact: true }).waitFor({ timeout: 30_000 });
  const after = await fitRoot.innerText();

  result.journeys.singleProductFit = {
    product: laptop.name,
    beforeHasScore: /Match with your stated preferences|Not enough recorded evidence/.test(before),
    staleNotice: true,
    changedOutcome: after.includes('Does not meet a must-have'),
    beforeExcerpt: before.split('\n').slice(0, 4),
    afterExcerpt: after.split('\n').slice(0, 4),
  };
  await shoot(page, 'package-g-fit-changed-1440');
  await page.close();
}

// ---------------- Journey 4: supplier comparison ----------------
{
  const page = await browser.newPage({ viewport: { width: 1440, height: 1200 } });
  attach(page);
  await page.goto(`${APP}/product/${offerProduct.productId}`, { waitUntil: 'networkidle' });
  await page.getByText('Reference offer · SCAN Computers', { exact: false }).first().waitFor({ timeout: 30_000 });
  const text = await page.locator('body').innerText();
  const external = page.locator('a[target="_blank"]', { hasText: /View offer at/ }).first();

  result.journeys.supplierComparison = {
    product: offerProduct.name,
    referenceShown: text.includes('Reference offer · SCAN Computers'),
    emptyReasonShown: text.includes('No other supplier has an available'),
    shippingBasisShown: text.includes('Item price before shipping'),
    externalVisible: await external.isVisible(),
    externalHref: (await external.getAttribute('href')) ?? null,
    internalBuyButtonCount: await page.getByRole('button', { name: 'Buy this offer' }).count(),
    liveOfferPair: 'implementation verified / live offer pair blocked',
  };
  await shoot(page, 'package-g-offers-1440');
  await page.close();
}

// ---------------- Journey 5: shop purchase, simulated failure, retry, one success ----------------
{
  const email = unique('buyer');
  const session = await register(email);
  const context = await browser.newContext({ viewport: { width: 1280, height: 1100 } });
  await context.addInitScript(
    ([key, value]) => window.sessionStorage.setItem(key, value),
    ['techwise.session', JSON.stringify(session)],
  );
  const page = await context.newPage();
  attach(page);

  const addToCart = async () => {
    await page.goto(`${APP}/product/${laptop.productId}`, { waitUntil: 'networkidle' });
    await page.getByRole('button', { name: 'Add to cart' }).click();
    await page.waitForTimeout(400);
  };

  await addToCart();
  await page.goto(`${APP}/cart`, { waitUntil: 'networkidle' });
  await page.getByLabel('Delivery address').fill('12 Acceptance Street, Cairo, Egypt');

  let firstCheckout = true;
  await page.route('**/api/v1/commerce/checkout', async (route) => {
    if (!firstCheckout) {
      await route.continue();
      return;
    }

    firstCheckout = false;
    const body = JSON.parse(route.request().postData() ?? '{}');
    body.simulatedOutcome = 'failed';
    await route.continue({ postData: JSON.stringify(body) });
  });

  await page.getByRole('button', { name: 'Place order' }).click();
  await page.getByText(/was not paid/).waitFor({ timeout: 30_000 });
  const failureText = await page.getByText(/was not paid/).innerText();
  await shoot(page, 'package-g-checkout-failed-1440');

  await addToCart();
  await page.goto(`${APP}/cart`, { waitUntil: 'networkidle' });
  await page.getByLabel('Delivery address').fill('12 Acceptance Street, Cairo, Egypt');
  await page.getByRole('button', { name: 'Place order' }).click();
  await page.getByText(/is paid/).waitFor({ timeout: 30_000 });
  const successText = await page.getByText(/is paid/).innerText();
  await shoot(page, 'package-g-checkout-paid-1440');

  const ordersResponse = await fetch(`${API}/api/v1/commerce/orders`, {
    headers: { Authorization: `Bearer ${session.accessToken}` },
  });
  const orders = await ordersResponse.json();
  const paid = orders.filter((order) => order.statusCode === 'Paid');

  result.journeys.shopPurchase = {
    email,
    failureMessage: failureText,
    successMessage: successText,
    paidOrderCount: paid.length,
    failedOrderCount: orders.filter((order) => order.statusCode === 'PaymentFailed').length,
    totalOrders: orders.length,
    paidReference: paid[0]?.orderReference ?? null,
  };

  await page.goto(`${APP}/orders`, { waitUntil: 'networkidle' });
  const paidReference = paid[0]?.orderReference ?? '__missing__';
  const historyShown = await page
    .getByText(paidReference, { exact: false })
    .first()
    .waitFor({ timeout: 20_000 })
    .then(() => true)
    .catch(() => false);
  result.journeys.shopPurchase.historyShowsPaid = historyShown;
  await shoot(page, 'package-g-orders-1440');
  await page.close();
  await context.close();
}

await browser.close();
await writeFile(`${out}/package-g-journeys.json`, JSON.stringify(result, null, 2));
console.log(JSON.stringify(result, null, 2));

const failures = [];
if (result.journeys.guestSearch.searchStatus !== 200) failures.push('guest search status');
if (!result.journeys.guestSearch.resultsMatch) failures.push('guest search results');
if (!result.journeys.guestSearch.productTitle.includes('AirPods')) failures.push('guest search product open');
if (result.journeys.guestSearch.backUrl !== 'query-restored') failures.push('Back did not restore query');
if (!result.journeys.guestSearch.emptyState) failures.push('honest empty state');
if (!result.journeys.signedInDecision.aiOrDeterministic) failures.push('decision badge');
if (!result.journeys.signedInDecision.hasExplanation) failures.push('decision explanation');
if (!result.journeys.signedInDecision.savedAfterRefresh) failures.push('saved comparison after refresh');
if (!result.journeys.singleProductFit.beforeHasScore) failures.push('fit before result');
if (!result.journeys.singleProductFit.changedOutcome) failures.push('fit changed outcome');
if (!result.journeys.supplierComparison.referenceShown) failures.push('offer reference');
if (!result.journeys.supplierComparison.emptyReasonShown) failures.push('offer empty reason');
if (!result.journeys.supplierComparison.externalVisible) failures.push('external offer action');
if (result.journeys.supplierComparison.internalBuyButtonCount !== 0) failures.push('internal buy on external offer');
if (!result.journeys.shopPurchase.failureMessage) failures.push('simulated failure message');
if (result.journeys.shopPurchase.paidOrderCount !== 1) failures.push('exactly one paid order');
if (!result.journeys.shopPurchase.historyShowsPaid) failures.push('orders history');
if (errors.length > 0) failures.push('console errors');

if (failures.length > 0) {
  console.error('FAILED:', failures.join(' | '));
  process.exitCode = 1;
} else {
  console.log('PASS package G journeys 1-5');
}

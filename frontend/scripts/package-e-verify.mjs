import { chromium } from 'playwright';
import { writeFile } from 'node:fs/promises';

const APP = 'http://localhost:5173';
const API = 'http://localhost:5080';
const out = 'D:/Projects/DEPI-Round5-Project/TechWise Web Application/docs/agent-progress/demo-sprint';
const PASSWORD = 'Phase10-E2E-pass!';

const email = `demo.offers.${Date.now()}@techwise.test`;
const reg = await fetch(`${API}/api/v1/auth/register`, {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ email, displayName: 'Demo Offers', password: PASSWORD }),
});
if (!reg.ok) throw new Error(`register ${reg.status}: ${await reg.text()}`);
const session = await reg.json();

const catalogue = await (await fetch(`${API}/api/v1/catalog/products?category=headphones&pageSize=50`)).json();

let target = null;
let offers = null;

for (const item of catalogue.items) {
  const productId = item.product.productId;
  const response = await fetch(`${API}/api/v1/catalog/products/${productId}/offers`);
  if (!response.ok) continue;
  const body = await response.json();
  if (body.length > 0) {
    target = item.product;
    offers = body;
    break;
  }
}

if (!target) throw new Error('No product with a recorded offer was found.');

const bestDeal = await (
  await fetch(`${API}/api/v1/catalog/products/${target.productId}/offers/best-deal`)
).json();

const invalidReference = await fetch(
  `${API}/api/v1/catalog/products/${target.productId}/offers/best-deal?referenceOfferId=${crypto.randomUUID()}`,
);
const invalidReferenceBody = await invalidReference.json().catch(() => null);

const unknownProduct = await fetch(`${API}/api/v1/catalog/products/${crypto.randomUUID()}/offers`);

const cartAttempt = await fetch(`${API}/api/v1/commerce/cart/items`, {
  method: 'POST',
  headers: {
    'Content-Type': 'application/json',
    Authorization: `Bearer ${session.accessToken}`,
  },
  body: JSON.stringify({ productId: target.productId, quantity: 1, offerId: offers[0].productOfferId }),
});
const cartAttemptBody = await cartAttempt.json().catch(() => null);

const result = {
  email,
  api: {
    productId: target.productId,
    productName: target.name,
    offersStatus: 200,
    offerCount: offers.length,
    offerId: offers[0].productOfferId,
    supplier: offers[0].supplier,
    nativePrice: offers[0].nativePrice,
    currencyCode: offers[0].currencyCode,
    conditionCode: offers[0].conditionCode,
    availabilityCode: offers[0].availabilityCode,
    shippingAmount: offers[0].shippingAmount,
    isPurchasableInternally: offers[0].isPurchasableInternally,
    sourceUrl: offers[0].sourceUrl,
    observedAt: offers[0].observedAt,
    bestDeal: {
      referenceOfferId: bestDeal.referenceOffer?.productOfferId ?? null,
      qualifyingCount: bestDeal.qualifyingOffers?.length ?? null,
      emptyReason: bestDeal.emptyReason,
      shippingBasis: bestDeal.shippingBasis,
      rule: bestDeal.rule,
    },
    invalidReference: {
      status: invalidReference.status,
      code: invalidReferenceBody?.code ?? invalidReferenceBody?.extensions?.code ?? null,
      detail: invalidReferenceBody?.detail ?? null,
    },
    unknownProductStatus: unknownProduct.status,
    externalCartAttempt: {
      status: cartAttempt.status,
      detail: cartAttemptBody?.detail ?? null,
    },
  },
};

const browser = await chromium.launch({ headless: true });
const context = await browser.newContext({ viewport: { width: 1440, height: 1400 } });
await context.addInitScript(
  ([key, value]) => window.sessionStorage.setItem(key, value),
  ['techwise.session', JSON.stringify(session)],
);
const page = await context.newPage();
const errors = [];
page.on('pageerror', (error) => errors.push('pageerror: ' + error.message));
page.on('console', (message) => {
  if (message.type() === 'error') errors.push('console: ' + message.text());
});

await page.goto(`${APP}/product/${target.productId}`, { waitUntil: 'networkidle' });

const panel = page.locator('div[class*="card"]', { has: page.getByText('Reference offer · SCAN Computers', { exact: false }) }).first();
await page.getByText('Reference offer · SCAN Computers', { exact: false }).first().waitFor({ timeout: 30_000 });

result.ui = await page.evaluate(() => {
  const text = document.body.innerText;

  const reference = [...document.querySelectorAll('p')].find((node) =>
    node.className.includes('offerPrice'),
  );

  const externalLinks = [...document.querySelectorAll('a')].filter((anchor) =>
    (anchor.getAttribute('href') ?? '').includes('scan.co.uk'),
  );

  const buyButtons = [...document.querySelectorAll('button')].filter((button) =>
    (button.textContent ?? '').includes('Buy this offer'),
  );

  return {
    hasReferenceHeadline: text.includes('Reference offer · SCAN Computers'),
    referencePrice: reference?.textContent?.trim() ?? null,
    hasRules: text.includes('Other suppliers only'),
    hasShippingBasis: text.includes('Item price before shipping'),
    hasEmptyReason: text.includes('No other supplier has an available'),
    hasConditionUnstated: text.includes('Condition not stated'),
    hasAvailabilityUnstated: text.includes('Availability not stated'),
    hasObservedDate: /observed\s+\w+\s+\d+,\s+\d{4}/.test(text),
    hasExternalRetailerNote: text.includes('external'),
    externalLinkCount: externalLinks.length,
    externalLinkHref: externalLinks[0]?.getAttribute('href') ?? null,
    externalLinkTarget: externalLinks[0]?.getAttribute('target') ?? null,
    internalBuyButtonCount: buyButtons.length,
    pageOverflowX: document.documentElement.scrollWidth > window.innerWidth + 1,
    consoleErrorCount: 0,
  };
});

// The offers panel must sit above the fit panel so the price context comes first.
await page.screenshot({ path: `${out}/package-e-offers-1440.png`, fullPage: true });

await page.getByRole('button', { name: /Is this right for me\?/ }).click();
await page.locator('#product-fit').waitFor({ timeout: 30_000 });

result.ui.sectionOrder = await page.evaluate(() => {
  const offersHeading = [...document.querySelectorAll('h2, h3')].find((node) =>
    (node.textContent ?? '').includes('Reference offer · SCAN Computers'),
  );
  const fit = document.querySelector('#product-fit');
  if (!offersHeading || !fit) {
    return { offersBeforeFit: false, found: false };
  }

  return {
    offersBeforeFit:
      offersHeading.compareDocumentPosition(fit) === Node.DOCUMENT_POSITION_FOLLOWING,
    found: true,
  };
});

await page.screenshot({ path: `${out}/package-e-offers-fit-order-1440.png`, fullPage: true });

// Mobile: no horizontal overflow and the retailer action stays reachable.
await page.setViewportSize({ width: 390, height: 1200 });
await page.waitForTimeout(400);
result.ui.mobile = await page.evaluate(() => ({
  scrollWidth: document.documentElement.scrollWidth,
  innerWidth: window.innerWidth,
  overflowX: document.documentElement.scrollWidth > window.innerWidth + 1,
  offersVisible: document.body.innerText.includes('Reference offer · SCAN Computers'),
}));
await page.screenshot({ path: `${out}/package-e-offers-390.png`, fullPage: true });

// Signed-out behaviour: the external retailer link needs no account, and no internal checkout appears.
await context.clearCookies();
const anonymous = await browser.newContext({ viewport: { width: 1280, height: 1000 } });
const anonPage = await anonymous.newPage();
await anonPage.goto(`${APP}/product/${target.productId}`, { waitUntil: 'networkidle' });
result.ui.signedOut = await anonPage.evaluate(() => {
  const text = document.body.innerText;
  return {
    hasExternalLink: [...document.querySelectorAll('a')].some((anchor) =>
      (anchor.getAttribute('href') ?? '').includes('scan.co.uk'),
    ),
    hasBuyButton: text.includes('Buy this offer'),
    hasSignInRedirect: location.pathname.includes('sign-in'),
  };
});

result.ui.consoleErrors = errors;
await browser.close();

await writeFile(`${out}/package-e-offers.json`, JSON.stringify(result, null, 2));
console.log(JSON.stringify(result, null, 2));

const failures = [];
if (result.api.offersStatus !== 200) failures.push('offers status');
if (result.api.offerCount < 1) failures.push('offer count');
if (result.api.supplier.supplierCode !== 'scan') failures.push('supplier code');
if (result.api.isPurchasableInternally !== false) failures.push('external offer marked internal');
if (result.api.bestDeal.referenceOfferId !== result.api.offerId) {
  failures.push('reference offer is not the single recorded offer');
}
if (result.api.bestDeal.qualifyingCount !== 0) failures.push('unexpected qualifying offers on a single-supplier build');
if (!result.api.bestDeal.emptyReason) failures.push('empty reason');
if (!result.api.bestDeal.rule) failures.push('comparison rule');
if (result.api.bestDeal.shippingBasis === null) failures.push('shipping basis');
if (result.api.invalidReference.status !== 400) failures.push('invalid reference status');
if (result.api.unknownProductStatus !== 404) failures.push('unknown product status');
if (result.api.externalCartAttempt.status !== 400) failures.push('external offer cart guard');
if (!result.ui.hasReferenceHeadline) failures.push('ui reference headline');
if (!result.ui.hasRules) failures.push('ui rule text');
if (!result.ui.hasShippingBasis) failures.push('ui shipping basis');
if (!result.ui.hasEmptyReason) failures.push('ui empty reason');
if (!result.ui.hasConditionUnstated) failures.push('ui condition');
if (!result.ui.hasAvailabilityUnstated) failures.push('ui availability');
if (result.ui.externalLinkCount < 1) failures.push('ui external link');
if (result.ui.externalLinkTarget !== '_blank') failures.push('ui external link target');
if (result.ui.internalBuyButtonCount !== 0) failures.push('ui internal buy button on external offer');
if (result.ui.pageOverflowX) failures.push('ui desktop overflow');
if (result.ui.mobile.overflowX) failures.push('ui mobile overflow');
if (!result.ui.sectionOrder.found || !result.ui.sectionOrder.offersBeforeFit) {
  failures.push('offers panel order');
}
if (result.ui.signedOut.hasBuyButton) failures.push('signed-out buy button');
if (!result.ui.signedOut.hasExternalLink) failures.push('signed-out external link');
if (errors.length > 0) failures.push('console errors');

if (failures.length > 0) {
  console.error('FAILED:', failures.join(' | '));
  process.exitCode = 1;
} else {
  console.log('PASS package E');
}

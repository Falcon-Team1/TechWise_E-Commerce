import { chromium } from 'playwright';
import { writeFile } from 'node:fs/promises';

const APP = 'http://localhost:5173';
const API = 'http://localhost:5080';
const out = 'D:/Projects/DEPI-Round5-Project/TechWise Web Application/docs/agent-progress/demo-sprint';

const catalogue = await (await fetch(`${API}/api/v1/catalog/products?category=laptops&pageSize=50&currency=GBP`)).json();
const laptop = catalogue.items
  .map((item) => item.product)
  .find((product) => product.name.includes('MSI Cyborg 14'));

const headphones = await (await fetch(`${API}/api/v1/catalog/products?category=headphones&pageSize=50&currency=GBP`)).json();
const headphone = headphones.items
  .map((item) => item.product)
  .find((product) => product.name.startsWith('1MORE iBFree Red'));

if (!laptop || !headphone) {
  throw new Error('Required catalogue products were not found.');
}

const browser = await chromium.launch({ headless: true });
const context = await browser.newContext({ viewport: { width: 1440, height: 1200 } });
const page = await context.newPage();
const errors = [];
page.on('pageerror', (error) => errors.push('pageerror: ' + error.message));
page.on('console', (message) => {
  if (message.type() === 'error') errors.push('console: ' + message.text());
});

const shot = (name) => page.screenshot({ path: `${out}/${name}.png`, fullPage: true });

const readResult = () =>
  page.evaluate(() => {
    const root = document.querySelector('[data-testid="product-fit-result"]');
    if (!root) return null;

    const groups = {};
    for (const group of root.querySelectorAll('[data-testid^="fit-group-"]')) {
      groups[group.getAttribute('data-testid')] = {
        heading: group.querySelector('h4')?.textContent?.trim() ?? null,
        checks: group.querySelectorAll('li').length,
      };
    }

    return {
      label: root.querySelector('[class*="fitResultLabel"]')?.textContent?.trim() ?? null,
      percent: root.querySelector('[data-testid="fit-percent"]')?.textContent?.trim() ?? null,
      coverage: root.querySelector('[class*="fitCoverage"]')?.textContent?.trim() ?? null,
      summary: root.querySelector('[class*="fitSummary"]')?.textContent?.trim() ?? null,
      generated: root.querySelector('[data-testid="fit-explanation-state"]')?.textContent?.trim() ?? null,
      fallback: root.querySelector('[class*="fitFallback"]')?.textContent?.trim() ?? null,
      groups,
      hasNoScoreCallout: root.innerText.includes('No match score is shown'),
    };
  });

async function openLaptopFit() {
  await page.goto(`${APP}/product/${laptop.productId}`, { waitUntil: 'networkidle' });
  await page.getByRole('button', { name: /Is this right for me\?/ }).click();
  await page.getByText('How much memory do you need?').waitFor({ timeout: 30_000 });
}

/** Clicks a fit action and waits for the separate explanation request it starts. */
async function checkWithExplanation(buttonName) {
  const explain = page.waitForResponse(
    (response) => response.url().includes('/product-fit/') && response.url().endsWith('/explain'),
    { timeout: 90_000 },
  );

  await page.getByRole('button', { name: buttonName }).click();
  await page.locator('[data-testid="product-fit-result"]').waitFor({ timeout: 30_000 });
  const response = await explain;
  await page.waitForTimeout(400);

  return { result: await readResult(), explainStatus: response.status() };
}

const result = {
  laptop: { productId: laptop.productId, name: laptop.name, price: laptop.referencePrice },
  headphone: { productId: headphone.productId, name: headphone.name, price: headphone.referencePrice },
  checks: {},
  errors,
};

// ---------- Laptop: a strong match, with a separately verified live explanation ----------
await openLaptopFit();
result.checks.questionCount = await page.locator('select, input[type="number"]').count();

await page.getByLabel(/How much memory do you need/).selectOption('min_16');
await page.getByLabel(/How much storage do you need/).selectOption('min_512');
await page.getByLabel(/What is the smallest screen/).selectOption('min_14');
await page.getByLabel(/Will you carry it every day/).selectOption('max_2kg');
await page.getByLabel(/What is the most you want to pay/).fill('2000');
result.checks.answeredBeforeFirstCheck = await page.getByText(/of 5 questions answered/).textContent();
await shot('packaged-fit-laptop-questions-1440');

// Live provider output is verified in the browser. The verdict arrives first; the narrative is a
// separate call, so a slow or rejected provider output can never block the result.
result.checks.strongAttempts = [];
for (let attempt = 0; attempt < 3; attempt += 1) {
  const attemptResult = await checkWithExplanation(attempt === 0 ? 'Check the fit' : 'Update result');
  result.checks.strongAttempts.push(attemptResult);

  if ((attemptResult.result?.generated ?? '').includes('Live AI')) {
    break;
  }
}

result.checks.strong = result.checks.strongAttempts.at(-1).result;
result.checks.liveExplanationVerified = (result.checks.strong?.generated ?? '').includes('Live AI');
await shot('packaged-fit-laptop-strong-1440');

// Change a meaningful must-have answer: the weight limit is now below the recorded weight.
await page.getByLabel(/Will you carry it every day/).selectOption('max_1_5kg');
await page.getByText('Your answers changed').waitFor({ timeout: 15_000 });
result.checks.staleNotice = await page.getByText('Your answers changed').isVisible();

const changed = await checkWithExplanation('Update result');
await page.getByText('Does not meet a must-have', { exact: true }).waitFor({ timeout: 15_000 });
result.checks.changed = changed.result;
await shot('packaged-fit-laptop-changed-1440');

// ---------- Headphones: insufficient evidence is stated, not scored ----------
await page.goto(`${APP}/product/${headphone.productId}`, { waitUntil: 'networkidle' });
await page.getByRole('button', { name: /Is this right for me\?/ }).click();
await page.getByText('Do you need active noise cancelling?').waitFor({ timeout: 30_000 });
await page.getByLabel(/Do you need active noise cancelling/).selectOption('need_anc');
await page.getByRole('button', { name: 'Check the fit' }).click();
await page.getByText('Not enough recorded evidence', { exact: true }).waitFor({ timeout: 30_000 });
await page.waitForTimeout(400);
result.checks.insufficient = await readResult();
await shot('packaged-fit-headphone-insufficient-1440');

// ---------- Mobile layout ----------
const mobile = await browser.newContext({ viewport: { width: 390, height: 900 } });
const mobilePage = await mobile.newPage();
await mobilePage.goto(`${APP}/product/${laptop.productId}`, { waitUntil: 'networkidle' });
await mobilePage.getByRole('button', { name: /Is this right for me\?/ }).click();
await mobilePage.getByText('How much memory do you need?').waitFor({ timeout: 30_000 });
result.checks.mobileOverflow = await mobilePage.evaluate(
  () => document.documentElement.scrollWidth > document.documentElement.clientWidth,
);
await mobilePage.screenshot({ path: `${out}/packaged-fit-laptop-390.png`, fullPage: true });
await mobile.close();

result.errors = errors;
await writeFile(`${out}/package-d-fit.json`, JSON.stringify(result, null, 2));
console.log(JSON.stringify(result, null, 2));

await browser.close();

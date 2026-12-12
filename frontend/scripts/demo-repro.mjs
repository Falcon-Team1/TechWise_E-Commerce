import { chromium } from 'playwright';

const outDir = 'D:/Projects/DEPI-Round5-Project/TechWise Web Application/docs/agent-progress/demo-sprint';

const browser = await chromium.launch({ headless: true });
const context = await browser.newContext({ viewport: { width: 1440, height: 1000 } });
const page = await context.newPage();
const requests = [];
const consoleErrors = [];
const responses = [];

page.on('request', (r) => {
  if (r.url().includes('/api/v1/')) requests.push(`${r.method()} ${r.url()}`);
});
page.on('response', (r) => {
  if (r.url().includes('/api/v1/search')) responses.push(`${r.status()} ${r.url()}`);
});
page.on('console', (m) => {
  if (m.type() === 'error') consoleErrors.push(m.text());
});
page.on('pageerror', (e) => consoleErrors.push(`pageerror: ${e.message}`));

await page.goto('http://localhost:5173/home', { waitUntil: 'networkidle' });
const hero = page.locator('section[aria-labelledby="home-title"]');
const heroInput = hero.getByRole('searchbox', { name: /search products/i });
await heroInput.fill('Apple AirPods 3rd Gen');

// Test Enter inside the hero form.
const responsePromise = page
  .waitForResponse((r) => r.url().includes('/api/v1/search') && r.request().method() === 'POST', { timeout: 60000 })
  .catch(() => null);
await heroInput.press('Enter');
const searchResponse = await responsePromise;
await page.waitForTimeout(2000);

const url = page.url();
const bodyText = await page.locator('body').innerText();
const productLinks = await page.locator('a[href^="/product/"]').count();
await page.screenshot({ path: outDir + '/after-home-search-enter.png', fullPage: true });

console.log(JSON.stringify({
  url,
  searchStatus: searchResponse?.status() ?? 'no request captured',
  productLinks,
  hasAirPodsResultHeading: /matching product/i.test(bodyText),
  hasAirPods: bodyText.includes('AirPods'),
  hasInterpretedAs: bodyText.includes('Interpreted as'),
  requests,
  responses,
  consoleErrors,
  bodyHead: bodyText.slice(0, 1200),
}, null, 2));

await browser.close();

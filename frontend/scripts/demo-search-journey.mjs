import { chromium } from 'playwright';

const outDir = 'D:/Projects/DEPI-Round5-Project/TechWise Web Application/docs/agent-progress/demo-sprint';
const browser = await chromium.launch({ headless: true });
const page = await browser.newPage({ viewport: { width: 1440, height: 1000 } });
const errors = [];
page.on('pageerror', (e) => errors.push(e.message));
page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text()); });

const result = {};

// 1. Home hero: click the hero's own Search button (not the header one).
await page.goto('http://localhost:5173/home', { waitUntil: 'networkidle' });
const hero = page.locator('section[aria-labelledby="home-title"]');
await hero.getByRole('searchbox', { name: /search products/i }).fill('Apple AirPods 3rd Gen');
const buttonResp = page.waitForResponse((r) => r.url().includes('/api/v1/search') && r.request().method() === 'POST', { timeout: 90000 }).catch(() => null);
await hero.getByRole('button', { name: /^search$/i }).click();
result.buttonStatus = (await buttonResp)?.status() ?? 'no request';
await page.waitForURL(/search-results/, { timeout: 20000 });
await page.waitForTimeout(1200);
result.buttonUrl = page.url();
result.buttonHasAirPods = (await page.locator('body').innerText()).includes('AirPods 3rd Gen');
result.buttonProductLinks = await page.locator('a[href^="/product/"]').count();

// 2. Open the first product and go Back.
await page.locator('a[href^="/product/"]').first().click();
await page.waitForURL(/\/product\//, { timeout: 20000 });
await page.waitForTimeout(1200);
result.productUrl = page.url();
result.productTitle = await page.locator('h1').first().innerText().catch(() => '');
await page.screenshot({ path: outDir + '/product-open.png', fullPage: true });
await page.goBack({ waitUntil: 'networkidle' });
await page.waitForTimeout(1000);
result.backUrl = page.url();
result.backHasQuery = page.url().includes('q=Apple');

// 3. Honest empty state: a recognised category with an impossible budget.
await page.goto('http://localhost:5173/search-results?q=laptop%20under%20100', { waitUntil: 'networkidle' });
await page.waitForTimeout(1500);
const emptyText = await page.locator('body').innerText();
result.emptyHasHeading = /Nothing satisfies every requirement/i.test(emptyText);
result.emptyProductLinks = await page.locator('a[href^="/product/"]').count();
await page.screenshot({ path: outDir + '/search-empty.png', fullPage: true });

// 4. Header search box.
await page.goto('http://localhost:5173/home', { waitUntil: 'networkidle' });
const headerSearch = page.getByPlaceholder('Search products, specs, or ask a question');
await headerSearch.fill('Sony headphones');
const headerResp = page.waitForResponse((r) => r.url().includes('/api/v1/search') && r.request().method() === 'POST', { timeout: 90000 }).catch(() => null);
await headerSearch.press('Enter');
result.headerStatus = (await headerResp)?.status() ?? 'no request';
await page.waitForURL(/search-results/, { timeout: 20000 });
await page.waitForTimeout(1000);
result.headerUrl = page.url();

// 5. Example chip from home.
await page.goto('http://localhost:5173/home', { waitUntil: 'networkidle' });
const chipResp = page.waitForResponse((r) => r.url().includes('/api/v1/search') && r.request().method() === 'POST', { timeout: 90000 }).catch(() => null);
await page.getByRole('link', { name: /Monitor under 300/i }).click();
result.chipStatus = (await chipResp)?.status() ?? 'no request';
await page.waitForURL(/search-results/, { timeout: 20000 });
await page.waitForTimeout(800);
result.chipUrl = page.url();

result.errors = errors;
console.log(JSON.stringify(result, null, 2));
await browser.close();
